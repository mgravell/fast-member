#if NET
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FastMember.CodeFixes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace FastMember.Generator.Tests
{
    public class MakePartialFixTests : GeneratorTestBase
    {
        [Theory]
        [InlineData("""
            // a comment
            class Outer
            {
                // another comment
                private sealed class Inner { public int Value { get; set; } }
                object Get(Inner obj) => FastMember.TypeAccessor.Create(typeof(Inner))[obj, "Value"];
            }
            """, """
            // a comment
            partial class Outer
            {
                // another comment
                private sealed partial class Inner { public int Value { get; set; } }
                object Get(Inner obj) => FastMember.TypeAccessor.Create(typeof(Inner))[obj, "Value"];
            }
            """)]
        [InlineData("""
            public static partial class Outer
            {
                [FastMember.GenerateAccessor]
                private unsafe struct Inner { public int Value; public int* Pointer; }
            }
            """, """
            public static partial class Outer
            {
                [FastMember.GenerateAccessor]
                private unsafe partial struct Inner { public int Value; public int* Pointer; }
            }
            """)]
        [InlineData("""
            internal record Outer
            {
                [FastMember.GenerateAccessor]
                private record struct Inner(int Value);
            }
            """, """
            internal partial record Outer
            {
                [FastMember.GenerateAccessor]
                private partial record struct Inner(int Value);
            }
            """)]
        public async Task MakesTypesPartial(string source, string expected)
        {
            var token = TestContext.Current.CancellationToken;
            source = source.Replace("\r\n", "\n");
            expected = expected.Replace("\r\n", "\n");

            using var workspace = new AdhocWorkspace();
            var compilation = Compile(source);
            var project = workspace.AddProject("Test", LanguageNames.CSharp).WithCompilationOptions(compilation.Options).WithMetadataReferences(compilation.References)
                .WithParseOptions(new CSharpParseOptions(LanguageVersion.Latest));
            var document = project.AddDocument("input.cs", source);

            var diagnostic = Assert.Single(Analyze(await document.Project.GetCompilationAsync(token)));
            var actions = new List<CodeAction>();
            await new MakePartialFixProvider().RegisterCodeFixesAsync(new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), token));
            var operation = Assert.IsType<ApplyChangesOperation>(Assert.Single(await Assert.Single(actions).GetOperationsAsync(token)));
            var changed = operation.ChangedSolution.GetDocument(document.Id);

            Assert.Equal(expected, (await changed.GetTextAsync(token)).ToString());
            // and that was the only problem
            var (code, diagnostics, _) = Run(Compile(expected));
            Assert.Empty(diagnostics);
            Assert.Contains("class FastMemberGeneratedAccessor", code);
        }

        [Fact]
        public async Task NoFixIfPartialWouldNotHelp()
        {
            using var workspace = new AdhocWorkspace();
            var compilation = Compile("class Outer { [FastMember.GenerateAccessor] private class Inner<T> { public T Value { get; set; } } }");
            var document = workspace.AddProject("Test", LanguageNames.CSharp).AddDocument("input.cs", "");
            await new MakePartialFixProvider().RegisterCodeFixesAsync(new CodeFixContext(document, Assert.Single(Analyze(compilation)), (_, _) => Assert.Fail("has a fix"), CancellationToken.None));
        }
    }
}
#endif
