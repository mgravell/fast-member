using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace FastMember.Generator
{
    /// <summary>
    /// Generates the accessor for each type that is used with FastMember, so that it doesn't need to be created at runtime
    /// </summary>
    [Generator(LanguageNames.CSharp)]
    public sealed class AccessorGenerator : IIncrementalGenerator
    {
        /// <summary>The tracking name of the step that provides each accessor, for testing</summary>
        public const string AccessorsStep = "Accessors";

        private const string AttributeName = "FastMember.GenerateAccessorAttribute";

        private static readonly DiagnosticDescriptor CannotGenerate = new("FM0001", "Accessor cannot be generated",
            "An accessor for '{0}' cannot be generated, so it will be created at runtime: {1}", "FastMember", DiagnosticSeverity.Warning, true);

        /// <inheritdoc/>
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var requested = context.SyntaxProvider.ForAttributeWithMetadataName(AttributeName,
                static (node, _) => true, static (ctx, token) => new EquatableArray<Candidate>(ParseAttributes(ctx, token).ToImmutableArray()))
                .SelectMany(static (x, _) => x);

            var used = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => IsPossibleUsage(node), ParseUsage)
                .Where(static x => x is not null).Select(static (x, _) => x!);

            context.RegisterSourceOutput(requested.Where(static x => x.Failure is not null), static (ctx, x)
                => ctx.ReportDiagnostic(Diagnostic.Create(CannotGenerate, x.Failure!.Location?.ToLocation(), x.Failure.Type, x.Failure.Reason)));

            // the same type is often used in many places
            var accessors = requested.Where(static x => x.Accessor is not null).Select(static (x, _) => x.Accessor!).Collect()
                .Combine(used.Collect())
                .SelectMany(static (x, _) => x.Left.AddRange(x.Right).GroupBy(static a => a.Type, StringComparer.Ordinal).Select(static g => g.First()).OrderBy(static a => a.Type, StringComparer.Ordinal))
                .WithTrackingName(AccessorsStep);

            context.RegisterImplementationSourceOutput(accessors, static (ctx, accessor)
                => ctx.AddSource(accessor.Name + ".g.cs", SourceText.From(AccessorWriter.Write(accessor), Encoding.UTF8)));
        }

        private static IEnumerable<Candidate> ParseAttributes(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
        {
            foreach (var attribute in context.Attributes)
            {
                // the type is an argument for [assembly: GenerateAccessor(typeof(Foo))], and otherwise is what has the attribute
                var type = context.TargetSymbol as ITypeSymbol ?? (attribute.ConstructorArguments.Length == 1 ? attribute.ConstructorArguments[0].Value as ITypeSymbol : null);
                if (type is null) continue;

                var accessor = AccessorParser.TryParse(type, context.SemanticModel.Compilation, out var reason, cancellationToken);
                yield return new Candidate(accessor, accessor is not null ? null
                    : new FailureModel(type.ToDisplayString(), reason!, LocationModel.Create(attribute.ApplicationSyntaxReference?.GetSyntax(cancellationToken).GetLocation())));
            }
        }

        // this runs for everything on every keystroke, so needs to be cheap
        private static bool IsPossibleUsage(SyntaxNode node) => node switch
        {
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name: var name }, ArgumentList.Arguments.Count: > 0 } => IsCreate(name),
            InvocationExpressionSyntax { Expression: SimpleNameSyntax name, ArgumentList.Arguments.Count: > 0 } => IsCreate(name), // using static
            ObjectCreationExpressionSyntax { Type: var type } => type is SimpleNameSyntax { Identifier.ValueText: "ObjectReader" } or QualifiedNameSyntax { Right.Identifier.ValueText: "ObjectReader" },
            ImplicitObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: > 1 } => true,
            _ => false,
        };
        private static bool IsCreate(SimpleNameSyntax name) => name.Identifier.ValueText is "Create" or "CreateAsync";

        private static AccessorModel? ParseUsage(GeneratorSyntaxContext context, CancellationToken cancellationToken)
        {
            var model = context.SemanticModel;
            if (model.GetSymbolInfo(context.Node, cancellationToken).Symbol is not IMethodSymbol { ContainingType: { ContainingNamespace: { Name: "FastMember", ContainingNamespace.IsGlobalNamespace: true } } owner } method) return null;
            // an older version of the library won't know what to do with the accessor
            if (owner.ContainingAssembly.GetTypeByMetadataName(AttributeName) is null) return null;

            var args = context.Node switch
            {
                InvocationExpressionSyntax invocation => invocation.ArgumentList.Arguments,
                BaseObjectCreationExpressionSyntax { ArgumentList: { } list } => list.Arguments,
                _ => default,
            };
            if (args.Count == 0) return null;

            ITypeSymbol? type = null;
            switch (owner.Name)
            {
                case "TypeAccessor" when !AllowsNonPublic():
                    type = GetTypeOf("type");
                    break;
                case "ObjectAccessor" when !AllowsNonPublic():
                    // this might be a base type of the actual object, in which case it isn't used
                    type = GetArgument("target") is { } target ? model.GetTypeInfo(target, cancellationToken).Type : null;
                    break;
                case "ObjectReader" when method.MethodKind == MethodKind.Constructor:
                    type = GetTypeOf("type");
                    break;
                case "ObjectReader" when method.TypeArguments.Length == 1:
                    type = method.TypeArguments[0];
                    break;
            }
            return type is null or IErrorTypeSymbol ? null : AccessorParser.TryParse(type, model.Compilation, out _, cancellationToken);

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
