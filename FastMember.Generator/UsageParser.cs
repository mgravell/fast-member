using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FastMember.Generator
{
    /// <summary>
    /// Finds the types that are used with FastMember
    /// </summary>
    internal static class UsageParser
    {
        // this runs for everything on every keystroke, so needs to be cheap
        public static bool IsPossibleUsage(SyntaxNode node) => node switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name: GenericNameSyntax name } } => IsCreate(name), // might not have arguments
            InvocationExpressionSyntax { Expression: GenericNameSyntax name } => IsCreate(name),
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name: var name }, ArgumentList.Arguments.Count: > 0 } => IsCreate(name),
            InvocationExpressionSyntax { Expression: SimpleNameSyntax name, ArgumentList.Arguments.Count: > 0 } => IsCreate(name), // using static
            ObjectCreationExpressionSyntax { Type: var type } => type is SimpleNameSyntax { Identifier.ValueText: "ObjectReader" } or QualifiedNameSyntax { Right.Identifier.ValueText: "ObjectReader" },
            ImplicitObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: > 1 } => true,
            _ => false,
        };
        private static bool IsCreate(SimpleNameSyntax name) => name.Identifier.ValueText is "Create" or "CreateAsync";

        /// <summary>
        /// Gets the type that is being accessed, if this is a use of FastMember and we can tell
        /// </summary>
        /// <param name="isBaseType">Whether the actual type could be something derived from this</param>
        public static ITypeSymbol? GetAccessedType(SyntaxNode node, SemanticModel model, out bool isBaseType, CancellationToken cancellationToken)
        {
            isBaseType = false;
            if (model.GetSymbolInfo(node, cancellationToken).Symbol is not IMethodSymbol { ContainingType: { ContainingNamespace: { Name: "FastMember", ContainingNamespace.IsGlobalNamespace: true } } owner } method) return null;
            // an older version of the library won't know what to do with the accessor
            if (owner.ContainingAssembly.GetTypeByMetadataName(AccessorGenerator.AttributeName) is null) return null;

            var args = node switch
            {
                InvocationExpressionSyntax invocation => invocation.ArgumentList.Arguments,
                BaseObjectCreationExpressionSyntax { ArgumentList: { } list } => list.Arguments,
                _ => default,
            };
            ITypeSymbol? type = null;
            switch (owner.Name)
            {
                case "TypeAccessor" when method.TypeArguments.Length == 1:
                    type = method.TypeArguments[0];
                    break;
                case "TypeAccessor" when !AllowsNonPublic():
                    type = GetTypeOf("type");
                    break;
                case "ObjectAccessor" when !AllowsNonPublic():
                    // this might be a base type of the actual object, in which case it isn't used
                    type = GetArgument("target") is { } target ? model.GetTypeInfo(target, cancellationToken).Type : null;
                    isBaseType = type is { IsSealed: false };
                    break;
                case "ObjectReader" when method.MethodKind == MethodKind.Constructor:
                    type = GetTypeOf("type");
                    break;
                case "ObjectReader" when method.TypeArguments.Length == 1:
                    type = method.TypeArguments[0];
                    break;
            }
            return type is IErrorTypeSymbol ? null : type;

            ExpressionSyntax? GetArgument(string name)
            {
                int index = -1;
                for (int i = 0; i < method.Parameters.Length; i++) if (method.Parameters[i].Name == name) index = i;
                for (int i = 0; i < args.Count; i++)
                {
                    if (args[i].NameColon is { } colon ? colon.Name.Identifier.ValueText == name : i == index) return args[i].Expression;
                }
                return null;
            }
            ITypeSymbol? GetTypeOf(string name)
            {
                var value = GetArgument(name);
                if (value is null or TypeOfExpressionSyntax) return Resolve(value, model);

                // or a variable or field that starts as typeof(Foo). It might have changed since, but then the worst that
                // can happen is an accessor that isn't used.
                ISymbol? symbol = model.GetSymbolInfo(value, cancellationToken).Symbol;
                if (symbol is not (ILocalSymbol or IFieldSymbol { IsReadOnly: true })) return null;
                var initializer = (symbol.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(cancellationToken) as VariableDeclaratorSyntax)?.Initializer?.Value;
                // a field can be in another file
                return initializer is null ? null : Resolve(initializer, initializer.SyntaxTree == model.SyntaxTree ? model : model.Compilation.GetSemanticModel(initializer.SyntaxTree));
            }
            ITypeSymbol? Resolve(ExpressionSyntax? value, SemanticModel model)
                => value is TypeOfExpressionSyntax expression ? model.GetTypeInfo(expression.Type, cancellationToken).Type : null;
            bool AllowsNonPublic() => GetArgument("allowNonPublicAccessors") is { } value && model.GetConstantValue(value, cancellationToken) is { HasValue: true, Value: true };
        }
    }
}
