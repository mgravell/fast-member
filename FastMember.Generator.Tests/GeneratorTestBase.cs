#if NET
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using FastMember.Generator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace FastMember.Generator.Tests
{
    public abstract class GeneratorTestBase
    {
        private static readonly ImmutableArray<MetadataReference> references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))
            .Split(Path.PathSeparator)
            .Where(x => Path.GetFileName(x) is var name && (name.StartsWith("System.") || name is "netstandard.dll" or "mscorlib.dll" or "FastMember.Signed.dll"))
            .Select(x => (MetadataReference)MetadataReference.CreateFromFile(x)).ToImmutableArray();

        protected static CSharpCompilation Compile(string source, string path = "input.cs", LanguageVersion version = LanguageVersion.Latest)
            => CSharpCompilation.Create("GeneratorTests", new[] { CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(version), path) },
                references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

        protected static GeneratorDriver CreateDriver(CSharpCompilation compilation) => CSharpGeneratorDriver.Create(
            new[] { new AccessorGenerator().AsSourceGenerator() }, parseOptions: (CSharpParseOptions)compilation.SyntaxTrees[0].Options,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        /// <summary>Runs the generator, and returns the code and any problems, including in compiling the result</summary>
        protected static (string Code, string Diagnostics, bool HasErrors) Run(CSharpCompilation compilation, bool aot = false)
        {
            var driver = CreateDriver(compilation).RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
            var result = driver.GetRunResult().Results.Single();
            if (result.Exception is not null) throw result.Exception;

            var code = string.Join("\n", result.GeneratedSources.OrderBy(x => x.HintName, StringComparer.Ordinal).Select(x => $"// {x.HintName}\n{x.SourceText}"));
            var all = Analyze(compilation, aot).Concat(diagnostics).Concat(output.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error || (x.Severity == DiagnosticSeverity.Warning && x.Location.SourceTree?.FilePath.EndsWith(".g.cs") == true))).ToList();
            return (code, string.Join("\n", all.Select(x => $"{x.Severity} {x.Id} {x.Location.GetLineSpan().StartLinePosition}: {x.GetMessage()}")), all.Any(x => x.Severity == DiagnosticSeverity.Error));
        }

        protected static ImmutableArray<Diagnostic> Analyze(Compilation compilation, bool aot = false)
            => compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new AccessorAnalyzer()), new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty, new Options(aot)))
                .GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult().OrderBy(x => x.Location.SourceSpan.Start).ToImmutableArray();

        private sealed class Options : AnalyzerConfigOptionsProvider
        {
            public Options(bool aot) => GlobalOptions = new Values(aot);
            public override AnalyzerConfigOptions GlobalOptions { get; }
            public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
            public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;

            private sealed class Values : AnalyzerConfigOptions
            {
                private readonly bool aot;
                public Values(bool aot) => this.aot = aot;
                public override bool TryGetValue(string key, out string value)
                {
                    value = aot && key == "build_property.EnableAotAnalyzer" ? "true" : null;
                    return value is not null;
                }
            }
        }
    }
}
#endif
