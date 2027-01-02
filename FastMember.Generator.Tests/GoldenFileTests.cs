#if NET
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace FastMember.Generator.Tests
{
    /// <summary>
    /// Each Data/*.input.cs has the exact code that should be generated (*.output.cs), and any diagnostics (*.output.txt).
    /// Both are updated in the source folder by every local run, so that any change is a diff to review.
    /// </summary>
    public class GoldenFileTests : GeneratorTestBase
    {
        public static IEnumerable<TheoryDataRow<string>> GetFiles()
            => Directory.GetFiles("Data", "*.input.cs").OrderBy(x => x).Select(x => new TheoryDataRow<string>(Path.GetFileName(x).Replace(".input.cs", "")));

        [Theory, MemberData(nameof(GetFiles))]
        public void GeneratesExpectedCode(string name)
        {
            var input = Path.Combine("Data", name + ".input.cs");
            var source = Read(input);
            // for example, "// langversion: 7.3"
            var version = LanguageVersion.Latest;
            const string Prefix = "// langversion: ";
            if (source.StartsWith(Prefix)) Assert.True(LanguageVersionFacts.TryParse(source.Split('\n')[0].Substring(Prefix.Length).Trim(), out version));

            // for example, "// properties: EnableAotAnalyzer=true"
            const string PropertiesPrefix = "// properties: ";
            var properties = source.StartsWith(PropertiesPrefix) ? source.Split('\n')[0].Substring(PropertiesPrefix.Length).Trim().Split(' ') : new string[0];

            var (code, diagnostics, hasErrors) = Run(Compile(source, name + ".input.cs", version), properties);
            Check(name + ".output.cs", code);
            Check(name + ".output.txt", diagnostics);
            Assert.False(hasErrors, diagnostics);
        }

        private static void Check(string file, string actual)
        {
            var expected = Read(Path.Combine("Data", file));
            if (expected != actual && GetSourceFolder() is { } folder && Directory.Exists(folder))
            {
                var path = Path.Combine(folder, "Data", file);
                if (actual.Length == 0) File.Delete(path);
                else File.WriteAllText(path, actual);
            }
            Assert.Equal(expected, actual);
        }

        private static string Read(string path) => File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n") : "";
        private static string GetSourceFolder([CallerFilePath] string path = null) => Path.GetDirectoryName(path);
    }
}
#endif
