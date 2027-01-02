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

        protected static GeneratorDriver CreateDriver(CSharpCompilation compilation, AnalyzerConfigOptionsProvider options = null) => CSharpGeneratorDriver.Create(
            new[] { new AccessorGenerator().AsSourceGenerator() }, parseOptions: (CSharpParseOptions)compilation.SyntaxTrees[0].Options, optionsProvider: options,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

        /// <summary>Runs the generator, and returns the code and any problems, including in compiling the result</summary>
        protected static (string Code, string Diagnostics, bool HasErrors) Run(CSharpCompilation compilation, params string[] properties)
        {
            var driver = CreateDriver(compilation, new Options(properties)).RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
            var result = driver.GetRunResult().Results.Single();
            if (result.Exception is not null) throw result.Exception;

            var code = string.Join("\n", result.GeneratedSources.OrderBy(x => x.HintName, StringComparer.Ordinal).Select(x => $"// {x.HintName}\n{x.SourceText}"));
            var all = Analyze(compilation, properties).Concat(diagnostics).Concat(output.GetDiagnostics().Where(x => x.Severity == DiagnosticSeverity.Error || (x.Severity == DiagnosticSeverity.Warning && x.Location.SourceTree?.FilePath.EndsWith(".g.cs") == true))).ToList();
            return (code, string.Join("\n", all.Select(x => $"{x.Severity} {x.Id} {x.Location.GetLineSpan().StartLinePosition}: {x.GetMessage()}")), all.Any(x => x.Severity == DiagnosticSeverity.Error));
        }

        protected static ImmutableArray<Diagnostic> Analyze(Compilation compilation, params string[] properties)
            => compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new AccessorAnalyzer()), new AnalyzerOptions(ImmutableArray<AdditionalText>.Empty, new Options(properties)))
                .GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult().OrderBy(x => x.Location.SourceSpan.Start).ToImmutableArray();

        /// <summary>The project properties that are visible to the compiler, such as "Name=value"</summary>
        private sealed class Options : AnalyzerConfigOptionsProvider
        {
            public Options(string[] properties) => GlobalOptions = new Values(properties.Select(x => x.Split('=')).ToDictionary(x => "build_property." + x[0], x => x[1]));
            public override AnalyzerConfigOptions GlobalOptions { get; }
            public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => GlobalOptions;
            public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => GlobalOptions;

            private sealed class Values : AnalyzerConfigOptions
            {
                private readonly Dictionary<string, string> values;
                public Values(Dictionary<string, string> values) => this.values = values;
                public override bool TryGetValue(string key, out string value) => values.TryGetValue(key, out value);
            }
        }
    }
}
#endif
