using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FastMember.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FastMember.CodeFixes
{
    /// <summary>
    /// Makes a type, and any types that contain it, partial, so that an accessor can be generated inside it
    /// </summary>
    [ExportCodeFixProvider(LanguageNames.CSharp), Shared]
    public sealed class MakePartialFixProvider : CodeFixProvider
    {
        /// <inheritdoc/>
        public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("FM0001", "FM0002", "FM0003");

        /// <inheritdoc/>
        public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

        /// <inheritdoc/>
        public override Task RegisterCodeFixesAsync(CodeFixContext context)
        {
            foreach (var diagnostic in context.Diagnostics)
            {
                if (diagnostic.Properties.TryGetValue(AccessorAnalyzer.MakePartialProperty, out var id) && id is not null)
                {
                    context.RegisterCodeFix(CodeAction.Create("Make type partial", token => MakePartialAsync(context.Document.Project, id, token), nameof(MakePartialFixProvider) + id), diagnostic);
                }
            }
            return Task.CompletedTask;
        }

        private static async Task<Solution> MakePartialAsync(Project project, string id, CancellationToken cancellationToken)
        {
            var solution = project.Solution;
            var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
            if (compilation is null || DocumentationCommentId.GetFirstSymbolForDeclarationId(id, compilation) is not INamedTypeSymbol type) return solution;

            var declarations = new List<TypeDeclarationSyntax>();
            for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType)
            {
                foreach (var reference in t.DeclaringSyntaxReferences)
                {
                    if (await reference.GetSyntaxAsync(cancellationToken).ConfigureAwait(false) is TypeDeclarationSyntax syntax && !syntax.Modifiers.Any(SyntaxKind.PartialKeyword)) declarations.Add(syntax);
                }
            }
            foreach (var file in declarations.GroupBy(x => x.SyntaxTree))
            {
                if (solution.GetDocument(file.Key) is not { } document) continue;
                var root = await file.Key.GetRootAsync(cancellationToken).ConfigureAwait(false);
                solution = solution.WithDocumentSyntaxRoot(document.Id, root.ReplaceNodes(file, static (_, current) => AddPartial(current)));
            }
            return solution;
        }

        private static TypeDeclarationSyntax AddPartial(TypeDeclarationSyntax type)
        {
            // it has to be the last modifier
            var partial = SyntaxFactory.Token(SyntaxKind.PartialKeyword).WithTrailingTrivia(SyntaxFactory.Space);
            if (type.Modifiers.Count == 0)
            {
                // keep any comments and indentation before it
                partial = partial.WithLeadingTrivia(type.Keyword.LeadingTrivia);
                type = type.WithKeyword(type.Keyword.WithLeadingTrivia());
            }
            return type.WithModifiers(type.Modifiers.Add(partial));
        }
    }
}
