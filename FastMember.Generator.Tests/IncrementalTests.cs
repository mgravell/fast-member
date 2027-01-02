#if NET
using System.Linq;
using FastMember.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace FastMember.Generator.Tests
{
    public class IncrementalTests : GeneratorTestBase
    {
        private const string Source = @"
using FastMember;
public class Foo { public int Id { get; set; } }
[GenerateAccessor] public class Bar { public string Name { get; set; } }
class Program { static object Get(Foo foo) => TypeAccessor.Create(typeof(Foo))[foo, ""Id""]; }";

        [Theory]
        [InlineData("class Program", "// a comment\nclass Program")]
        [InlineData("static object Get", "static int Other() => 42; static object Get")]
        public void UnrelatedChangesAreCached(string from, string to)
            => Assert.All(GetReasons(Source.Replace(from, to)), x => Assert.True(x is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged, x.ToString()));

        [Fact]
        public void OnlyTheAffectedAccessorChanges()
            => Assert.Equal(new[] { IncrementalStepRunReason.Unchanged, IncrementalStepRunReason.Modified }, GetReasons(Source.Replace("int Id", "long Id")));

        // in order of type name, so Bar and then Foo
        private static IncrementalStepRunReason[] GetReasons(string edited)
        {
            Assert.NotEqual(Source, edited);
            var compilation = Compile(Source);
            var driver = CreateDriver(compilation).RunGenerators(compilation);
            var tree = compilation.SyntaxTrees.Single();
            driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(edited, (CSharpParseOptions)tree.Options, tree.FilePath)));

            var reasons = driver.GetRunResult().Results.Single().TrackedSteps[AccessorGenerator.AccessorsStep].SelectMany(x => x.Outputs).Select(x => x.Reason).ToArray();
            Assert.Equal(2, reasons.Length);
            return reasons;
        }
    }
}
#endif
