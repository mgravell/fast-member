using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace FastMember.Generator
{
    /// <summary>
    /// Reports types that don't get a generated accessor, where that matters
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class AccessorAnalyzer : DiagnosticAnalyzer
    {
        /// <summary>A property of each diagnostic that making a type partial would fix: the documentation id of the type</summary>
        public const string MakePartialProperty = "MakePartial";

        private static readonly DiagnosticDescriptor
            CannotGenerate = new("FM0001", "Accessor cannot be generated",
                "An accessor for '{0}' cannot be generated, so it will be created at runtime: {1}", "FastMember", DiagnosticSeverity.Warning, true),
            CouldBePartial = new("FM0002", "Accessor could be generated if the type was partial",
                "The accessor for '{0}' will be created at runtime, because generated code can't access the type; to fix this, make it (and any type that contains it) partial", "FastMember", DiagnosticSeverity.Info, true),
            NotAvailableWithAot = new("FM0003", "Type cannot be accessed with native AOT",
                "'{0}' has no generated accessor, so this will fail with native AOT: {1}", "FastMember", DiagnosticSeverity.Warning, true);

        /// <inheritdoc/>
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(CannotGenerate, CouldBePartial, NotAvailableWithAot);

        /// <inheritdoc/>
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(static context =>
            {
                if (context.Compilation.GetTypeByMetadataName(AccessorGenerator.AttributeName) is not { } attribute) return;

                // this is also set by PublishAot and IsAotCompatible
                bool isAot = context.Options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.EnableAotAnalyzer", out var value)
                    && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

                bool isAutomatic = AccessorGenerator.IsAutomatic(context.Options.AnalyzerConfigOptionsProvider);

                context.RegisterSyntaxNodeAction(context => AnalyzeAttribute(context, attribute), SyntaxKind.Attribute);
                // without either of these, it is fine for everything to be created at runtime
                if (isAot || isAutomatic) context.RegisterSyntaxNodeAction(context => AnalyzeUsage(context, attribute, isAot, isAutomatic),
                    SyntaxKind.InvocationExpression, SyntaxKind.ObjectCreationExpression, SyntaxKind.ImplicitObjectCreationExpression);
            });
        }

        private static void AnalyzeAttribute(SyntaxNodeAnalysisContext context, INamedTypeSymbol attributeType)
        {
            var attribute = (AttributeSyntax)context.Node;
            var model = context.SemanticModel;
            if (!SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(attribute, context.CancellationToken).Symbol?.ContainingType, attributeType)) return;

            var type = attribute.Parent?.Parent is BaseTypeDeclarationSyntax declaration ? model.GetDeclaredSymbol(declaration, context.CancellationToken)
                : attribute.ArgumentList?.Arguments.FirstOrDefault()?.Expression is TypeOfExpressionSyntax expression ? model.GetTypeInfo(expression.Type, context.CancellationToken).Type : null;
            if (type is null or IErrorTypeSymbol || AccessorParser.TryParse(type, context.Compilation, out var reason, context.CancellationToken) is not null) return;

            Report(context, CannotGenerate, type, reason);
        }

        private static void AnalyzeUsage(SyntaxNodeAnalysisContext context, INamedTypeSymbol attributeType, bool isAot, bool isAutomatic)
        {
            if (!UsageParser.IsPossibleUsage(context.Node)) return;
            if (UsageParser.GetAccessedType(context.Node, context.SemanticModel, out bool isBaseType, context.CancellationToken) is not { } type) return;
            if (AccessorParser.TryParse(type, context.Compilation, out var reason, context.CancellationToken) is not null)
            {
                if (isAutomatic || IsRequested(type, context.Compilation, attributeType)) return;
                reason = "FastMemberGenerateAccessors is false for this project, and the type does not have [GenerateAccessor]";
            }

            if (isAot)
            {
                // don't guess what the actual type will be
                bool isUnknown = AccessorParser.HasTypeParameters(type) || (isBaseType && (type.IsAbstract || type.SpecialType == SpecialType.System_Object || type.TypeKind is TypeKind.Interface or TypeKind.Dynamic));
                // the one dynamic type that doesn't need an accessor
                bool isExpando = type.ToDisplayString() == "System.Dynamic.ExpandoObject";
                if (!isUnknown && !isExpando && !HasAccessorElsewhere(type)) Report(context, NotAvailableWithAot, type, reason);
            }
            else if (CanFixWithPartial(type, context.Compilation, context.CancellationToken))
            {
                Report(context, CouldBePartial, type, null);
            }
        }

        private static bool IsRequested(ITypeSymbol type, Compilation compilation, INamedTypeSymbol attributeType)
            => type.GetAttributes().Any(x => SymbolEqualityComparer.Default.Equals(x.AttributeClass, attributeType))
            || compilation.Assembly.GetAttributes().Any(x => SymbolEqualityComparer.Default.Equals(x.AttributeClass, attributeType)
                && x.ConstructorArguments.Length == 1 && SymbolEqualityComparer.Default.Equals(x.ConstructorArguments[0].Value as ITypeSymbol, type));

        // another project can have generated an accessor for its own type
        private static bool HasAccessorElsewhere(ITypeSymbol type)
            => type.GetAttributes().Any(static x => IsGeneratedAccessor(x) && x.ConstructorArguments.Length == 1)
            || type.ContainingAssembly?.GetAttributes().Any(x => IsGeneratedAccessor(x) && x.ConstructorArguments.Length == 2 && SymbolEqualityComparer.Default.Equals(x.ConstructorArguments[0].Value as ITypeSymbol, type)) == true;
        private static bool IsGeneratedAccessor(AttributeData attribute)
            => attribute.AttributeClass is { Name: "GeneratedAccessorAttribute", ContainingNamespace: { Name: "FastMember", ContainingNamespace.IsGlobalNamespace: true } };

        private static bool CanFixWithPartial(ITypeSymbol type, Compilation compilation, CancellationToken cancellationToken)
            => !compilation.IsSymbolAccessibleWithin(type, compilation.Assembly)
            && AccessorParser.TryParse(type, compilation, out _, cancellationToken, assumePartial: true) is not null;

        private static void Report(SyntaxNodeAnalysisContext context, DiagnosticDescriptor descriptor, ITypeSymbol type, string? reason)
        {
            var properties = ImmutableDictionary<string, string?>.Empty;
            if (CanFixWithPartial(type, context.Compilation, context.CancellationToken)) properties = properties.Add(MakePartialProperty, type.GetDocumentationCommentId());
            context.ReportDiagnostic(Diagnostic.Create(descriptor, context.Node.GetLocation(), properties, type.ToDisplayString(), reason));
        }
    }
}
