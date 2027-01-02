using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace FastMember.Generator
{
    /// <summary>
    /// Generates the accessor for each type that is used with FastMember, so that it doesn't need to be created at runtime
    /// </summary>
    /// <remarks><see cref="AccessorAnalyzer"/> reports any problems, as a generator's diagnostics can't have code fixes</remarks>
    [Generator(LanguageNames.CSharp)]
    public sealed class AccessorGenerator : IIncrementalGenerator
    {
        /// <summary>The tracking name of the step that provides each accessor, for testing</summary>
        public const string AccessorsStep = "Accessors";

        internal const string AttributeName = "FastMember.GenerateAccessorAttribute";

        /// <inheritdoc/>
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var requested = context.SyntaxProvider.ForAttributeWithMetadataName(AttributeName,
                static (node, _) => true, static (ctx, token) => new EquatableArray<AccessorModel>(ParseAttributes(ctx, token).ToImmutableArray()))
                .SelectMany(static (x, _) => x);

            var used = context.SyntaxProvider.CreateSyntaxProvider(static (node, _) => UsageParser.IsPossibleUsage(node), ParseUsage)
                .Where(static x => x is not null).Select(static (x, _) => x!);

            var usedIfAutomatic = used.Collect().Combine(context.AnalyzerConfigOptionsProvider.Select(static (x, _) => IsAutomatic(x)))
                .Select(static (x, _) => x.Right ? x.Left : ImmutableArray<AccessorModel>.Empty);

            // the same type is often used in many places
            var accessors = requested.Collect()
                .Combine(usedIfAutomatic)
                .SelectMany(static (x, _) => x.Left.AddRange(x.Right).GroupBy(static a => a.Type, StringComparer.Ordinal).Select(static g => g.First()).OrderBy(static a => a.Type, StringComparer.Ordinal))
                .WithTrackingName(AccessorsStep);

            context.RegisterImplementationSourceOutput(accessors, static (ctx, accessor)
                => ctx.AddSource(accessor.Name + ".g.cs", SourceText.From(AccessorWriter.Write(accessor), Encoding.UTF8)));
        }

        /// <summary>
        /// Whether to generate accessors for types that are used, and not only for those that ask for one
        /// </summary>
        internal static bool IsAutomatic(AnalyzerConfigOptionsProvider options)
            => !(options.GlobalOptions.TryGetValue("build_property.FastMemberGenerateAccessors", out var value) && string.Equals(value.Trim(), "false", StringComparison.OrdinalIgnoreCase));

        private static IEnumerable<AccessorModel> ParseAttributes(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
        {
            foreach (var attribute in context.Attributes)
            {
                // the type is an argument for [assembly: GenerateAccessor(typeof(Foo))], and otherwise is what has the attribute
                var type = context.TargetSymbol as ITypeSymbol ?? (attribute.ConstructorArguments.Length == 1 ? attribute.ConstructorArguments[0].Value as ITypeSymbol : null);
                if (type is null) continue;

                if (AccessorParser.TryParse(type, context.SemanticModel.Compilation, out _, cancellationToken) is { } accessor) yield return accessor;
            }
        }

        private static AccessorModel? ParseUsage(GeneratorSyntaxContext context, CancellationToken cancellationToken)
            => UsageParser.GetAccessedType(context.Node, context.SemanticModel, out _, cancellationToken) is { } type
                ? AccessorParser.TryParse(type, context.SemanticModel.Compilation, out _, cancellationToken) : null;
    }
}
