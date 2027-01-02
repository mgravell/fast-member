using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FastMember.Generator
{
    /// <summary>
    /// Describes the accessor for a type, following the same rules as the runtime version (TypeAccessor.CreateNew)
    /// </summary>
    internal static class AccessorParser
    {
        private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat;

        /// <summary>
        /// Gets the accessor, or the reason that there isn't one; in that case, the runtime version is used.
        /// </summary>
        /// <param name="assumePartial">Whether to treat the type as being partial, to see whether that would help</param>
        public static AccessorModel? TryParse(ITypeSymbol symbol, Compilation compilation, out string? reason, CancellationToken cancellationToken, bool assumePartial = false)
        {
            reason = null;
            if (symbol is not INamedTypeSymbol type || type.TypeKind is not (TypeKind.Class or TypeKind.Struct or TypeKind.Interface) || type.IsStatic || type.IsAnonymousType || type.IsTupleType)
            {
                reason = "only classes, structs and interfaces are supported";
                return null;
            }
            if (type.IsRefLikeType)
            {
                reason = "it is a ref struct";
                return null;
            }
            if (HasTypeParameters(type))
            {
                reason = "it is an open generic type";
                return null;
            }
            if (!SymbolEqualityComparer.Default.Equals(type.OriginalDefinition.ContainingAssembly, compilation.Assembly))
            {
                // the runtime looks for the accessor in the assembly that defines the type
                reason = "it is defined in another project";
                return null;
            }
            var dynamicProvider = compilation.GetTypeByMetadataName("System.Dynamic.IDynamicMetaObjectProvider");
            if (dynamicProvider is not null && type.AllInterfaces.Contains(dynamicProvider, SymbolEqualityComparer.Default))
            {
                reason = "it is a dynamic type";
                return null;
            }
            for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType)
            {
                if (t.IsFileLocal)
                {
                    reason = "it is a file-local type";
                    return null;
                }
            }

            var partials = GetPartials(type, assumePartial, cancellationToken);
            if (partials.IsEmpty && !compilation.IsSymbolAccessibleWithin(type, compilation.Assembly))
            {
                bool isGeneric = false;
                for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType) isGeneric |= t.IsGenericType;
                reason = isGeneric ? "it is generic, and is not accessible" : "it is not accessible; if it is a class or struct, make it (and any type that contains it) partial";
                return null;
            }

            bool isStruct = type.TypeKind == TypeKind.Struct;
            if (isStruct && !IsAvailable("System.Runtime.CompilerServices.Unsafe", false))
            {
                reason = "structs need System.Runtime.CompilerServices.Unsafe, which is not available";
                return null;
            }
            bool haveUnsafeAccessor = IsAvailable("System.Runtime.CompilerServices.UnsafeAccessorAttribute", true);

            var members = ImmutableArray.CreateBuilder<MemberModel>();
            var found = new Dictionary<string, ISymbol>();
            // as at runtime: all properties before any fields, and the most derived first
            foreach (var property in GetHierarchy(type).SelectMany(t => t.GetMembers().OfType<IPropertySymbol>()))
            {
                if (property.IsStatic || property.Parameters.Length != 0 || property.DeclaredAccessibility != Accessibility.Public || found.ContainsKey(property.Name)) continue;
                found.Add(property.Name, property);

                bool canRead = IsPublic(property.GetMethod), canWrite;
                if (property.ReturnsByRef || property.ReturnsByRefReadonly) canWrite = canRead && property.ReturnsByRef;
                else canWrite = IsPublic(property.SetMethod);
                if (!TryAdd(property, property.Type, canRead, canWrite, property.SetMethod?.IsInitOnly == true, out reason)) return null;
            }
            foreach (var field in GetHierarchy(type).SelectMany(t => t.GetMembers().OfType<IFieldSymbol>()))
            {
                if (field.IsStatic || field.IsConst || field.DeclaredAccessibility != Accessibility.Public || found.ContainsKey(field.Name)) continue;
                found.Add(field.Name, field);

                if (field.IsFixedSizeBuffer)
                {
                    reason = $"'{field.Name}' is a fixed-size buffer";
                    return null;
                }
                if (!TryAdd(field, field.Type, true, true, field.IsReadOnly, out reason)) return null;
            }

            var create = AccessKind.None;
            if (type.TypeKind == TypeKind.Class && !type.IsAbstract
                && type.InstanceConstructors.FirstOrDefault(c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public) is { } ctor)
            {
                create = AccessKind.Direct;
                if (HasRequiredMembers(type) && !HasAttribute(ctor, "SetsRequiredMembersAttribute"))
                {
                    if (!CanUseUnsafeAccessor(type))
                    {
                        reason = "it has required members";
                        return null;
                    }
                    create = AccessKind.Unsafe;
                }
                if (IsObsoleteError(ctor))
                {
                    reason = "its constructor is obsolete";
                    return null;
                }
            }

            var typeName = type.ToDisplayString(TypeFormat);
            // trimming doesn't otherwise know that GetMembers includes the members of these
            bool haveDynamicDependency = type.TypeKind == TypeKind.Interface && IsAvailable("System.Diagnostics.CodeAnalysis.DynamicDependencyAttribute", true);
            var inherited = haveDynamicDependency ? type.AllInterfaces.Select(x => x.ToDisplayString(TypeFormat)).ToImmutableArray() : ImmutableArray<string>.Empty;
            return new AccessorModel(typeName, GetAccessorName(type, typeName),
                type.ContainingNamespace.IsGlobalNamespace ? null : type.ContainingNamespace.ToDisplayString(TypeFormat.WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted)),
                new(partials), isStruct, create, new(members.ToImmutable()), new(inherited));

            // libraries can have their own internal copies of framework types, and a copy of an attribute that the runtime
            // has to understand is no use
            bool IsAvailable(string name, bool mustBeFramework) => compilation.GetTypeByMetadataName(name) is { } found && compilation.IsSymbolAccessibleWithin(found, compilation.Assembly)
                && (!mustBeFramework || SymbolEqualityComparer.Default.Equals(found.ContainingAssembly, compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly));

            bool CanUseUnsafeAccessor(INamedTypeSymbol declaringType) => haveUnsafeAccessor && !declaringType.IsGenericType && declaringType.ContainingType?.IsGenericType != true;

            bool TryAdd(ISymbol member, ITypeSymbol memberType, bool canRead, bool canWrite, bool isReadOnly, out string? reason)
            {
                reason = null;
                if (memberType.IsRefLikeType || memberType.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)
                {
                    canRead = canWrite = false; // can't be boxed
                }
                if ((canRead || canWrite) && IsObsoleteError(member))
                {
                    reason = $"'{member.Name}' is obsolete";
                    return false;
                }
                var write = canWrite ? AccessKind.Direct : AccessKind.None;
                if (canWrite && isReadOnly)
                {
                    if (!CanUseUnsafeAccessor(member.ContainingType))
                    {
                        reason = $"'{member.Name}' is {(member is IFieldSymbol ? "readonly" : "init-only")}";
                        return false;
                    }
                    write = AccessKind.Unsafe;
                }
                bool isHidden = type.TypeKind == TypeKind.Interface
                    ? !SymbolEqualityComparer.Default.Equals(member.ContainingType, type)
                    : GetHierarchy(type).TakeWhile(t => !SymbolEqualityComparer.Default.Equals(t, member.ContainingType)).Any(t => t.GetMembers(member.Name).Any(m => !m.IsOverride));
                members.Add(new MemberModel(member.Name,
                    memberType.SpecialType == SpecialType.System_Object || memberType.TypeKind == TypeKind.Dynamic ? null : memberType.ToDisplayString(TypeFormat),
                    member.ContainingType.ToDisplayString(TypeFormat), isHidden, member is IFieldSymbol,
                    canRead ? AccessKind.Direct : AccessKind.None, write));
                return true;
            }
        }

        private static IEnumerable<INamedTypeSymbol> GetHierarchy(INamedTypeSymbol type)
        {
            if (type.TypeKind == TypeKind.Interface) return new[] { type }.Concat(type.AllInterfaces);
            return Walk(type);

            static IEnumerable<INamedTypeSymbol> Walk(INamedTypeSymbol type)
            {
                for (INamedTypeSymbol? t = type; t is not null; t = t.BaseType) yield return t;
            }
        }

        private static bool IsPublic(IMethodSymbol? method) => method is { DeclaredAccessibility: Accessibility.Public };

        private static bool HasRequiredMembers(INamedTypeSymbol type)
            => GetHierarchy(type).SelectMany(t => t.GetMembers()).Any(m => m is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true });

        private static bool HasAttribute(ISymbol symbol, string name) => symbol.GetAttributes().Any(a => a.AttributeClass?.Name == name);

        // this can't be suppressed in the generated code, unlike a warning
        private static bool IsObsoleteError(ISymbol symbol)
            => symbol.GetAttributes().Any(a => a.AttributeClass is { Name: "ObsoleteAttribute", ContainingNamespace.Name: "System" }
                && a.ConstructorArguments.Length == 2 && a.ConstructorArguments[1].Value is true);

        public static bool HasTypeParameters(ITypeSymbol type) => type switch
        {
            ITypeParameterSymbol => true,
            IArrayTypeSymbol array => HasTypeParameters(array.ElementType),
            IPointerTypeSymbol pointer => HasTypeParameters(pointer.PointedAtType),
            INamedTypeSymbol named => named.IsUnboundGenericType || named.TypeArguments.Any(HasTypeParameters) || (named.ContainingType is { } outer && HasTypeParameters(outer)),
            _ => false,
        };

        // Only classes and structs, as older compilers and runtimes don't allow types inside an interface, and only
        // if nothing is generic, because an attribute can't refer to the accessor for a specific closed type.
        private static ImmutableArray<PartialType> GetPartials(INamedTypeSymbol type, bool assumePartial, CancellationToken cancellationToken)
        {
            var result = ImmutableArray.CreateBuilder<PartialType>();
            for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType)
            {
                if (t.IsGenericType || t.TypeKind is not (TypeKind.Class or TypeKind.Struct)) return ImmutableArray<PartialType>.Empty;
                if (t.DeclaringSyntaxReferences.Length == 0 || t.DeclaringSyntaxReferences[0].GetSyntax(cancellationToken) is not TypeDeclarationSyntax syntax
                    || !(assumePartial || syntax.Modifiers.Any(SyntaxKind.PartialKeyword))) return ImmutableArray<PartialType>.Empty;
                var keyword = (t.IsRecord ? "record " : "") + (t.TypeKind == TypeKind.Struct ? "struct" : t.IsRecord ? "" : "class");
                result.Insert(0, new PartialType($"partial {keyword.Trim()} {Escape(t.Name)}"));
            }
            return result.ToImmutable();
        }

        public static string Escape(string name) => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None || SyntaxFacts.GetContextualKeywordKind(name) != SyntaxKind.None ? "@" + name : name;

        // the hash is because different types can otherwise give the same name, such as A.B_C and A_B.C
        private static string GetAccessorName(INamedTypeSymbol type, string typeName)
        {
            uint hash = 2166136261;
            foreach (char c in typeName) hash = unchecked((hash ^ c) * 16777619);
            var name = new StringBuilder();
            foreach (char c in type.Name) name.Append(SyntaxFacts.IsIdentifierPartCharacter(c) ? c : '_');
            return name.Append('_').Append(hash.ToString("x8")).ToString();
        }
    }
}
