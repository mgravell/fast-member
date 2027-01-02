using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using FastMember.Generator.Tests.Types;
using FastMemberTests;
using Xunit;

namespace FastMember.Generator.Tests
{
    /// <summary>
    /// Checks that the generated accessors do exactly what the runtime accessors do
    /// </summary>
    public class ComparisonTests
    {
        private static readonly MethodInfo createRuntime = typeof(TypeAccessor).GetMethod("CreateNew", BindingFlags.Static | BindingFlags.NonPublic, null, new[] { typeof(Type), typeof(bool) }, null);
        internal static TypeAccessor CreateRuntime(Type type) => (TypeAccessor)createRuntime.Invoke(null, new object[] { type, false });

        private static IEnumerable<(Type Type, Func<object> Create)> GetCases()
        {
            yield return New<Simple>();
            yield return New<Awkward>();
            yield return New<Empty>();
            yield return (typeof(Abstract), () => null);
            yield return (typeof(NoDefaultConstructor), () => new NoDefaultConstructor(1));
            yield return (typeof(PrivateConstructor), PrivateConstructor.Create);
            yield return New<Types.Internal>();
            yield return (typeof(ThrowingConstructor), () => null);
            yield return New<Generic<int>>();
            yield return New<Generic<string>>();
            yield return (typeof(GlobalType), () => new GlobalType());
            yield return New<Base>();
            yield return New<Derived>();
            yield return New<DerivedAgain>();
            yield return (Container.SecretType, () => Activator.CreateInstance(Container.SecretType));
            yield return New<@partial>();
            yield return (typeof(IDerived), () => new Implementation());
#if NET // not available: Unsafe.Unbox and UnsafeAccessor
            yield return New<MutableStruct>();
            yield return (Container.SecretStructType, () => Activator.CreateInstance(Container.SecretStructType));
            yield return New<Modern>();
            yield return New<DerivedModern>();
            yield return (typeof(Required), () => new Required { Value = 1, Text = "a" });
            yield return (typeof(ReadOnlyFields), () => new ReadOnlyFields(1));
            yield return New<Types.Record>();
            yield return (typeof(RecordStruct), () => new RecordStruct(1, "a"));
            yield return New<Experiments>();
#endif
            (Type, Func<object>) New<T>() where T : new() => (typeof(T), () => new T());
        }

        public static IEnumerable<TheoryDataRow<string>> GetNames() => GetCases().Select(x => new TheoryDataRow<string>(x.Type.ToString()));

        [Theory, MemberData(nameof(GetNames))]
        public void MatchesRuntime(string name)
        {
            Requires.RuntimeCode();
            var (type, create) = GetCases().Single(x => x.Type.ToString() == name);
            TypeAccessor generated = TypeAccessor.Create(type), runtime = CreateRuntime(type);
            Assert.IsAssignableFrom<GeneratedTypeAccessor>(generated);
            Assert.IsNotAssignableFrom<GeneratedTypeAccessor>(runtime);

            foreach (var member in GetMemberNames(type, runtime))
            {
                Assert.Equal(GetResults(runtime, create, member), GetResults(generated, create, member));
            }
        }

#if NET10_0
        /// <summary>
        /// Native AOT can't create the runtime accessors to compare with, so Data/RuntimeResults.txt has a hash of what they do
        /// for each member. Like the golden files, it is updated in the source folder by every local run that isn't native.
        /// </summary>
        [Fact]
        public void MatchesRecordedResults()
        {
            const string FileName = "RuntimeResults.txt";
            var path = Path.Combine(AppContext.BaseDirectory, "Data", FileName);
            var expected = File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>();
            var actual = new List<string>();
            foreach (var (type, create) in GetCases())
            {
                var prefix = type + " | ";
                var accessor = Requires.CanCreateCode ? CreateRuntime(type) : TypeAccessor.Create(type);
                // trimming removes the members that can't be accessed, so these also come from the file
                var members = Requires.CanCreateCode ? GetMemberNames(type, accessor)
                    : expected.Where(x => x.StartsWith(prefix)).Select(x => x.Split(" | ")[1]).Select(x => x == "(null)" ? null : x);
                foreach (var member in members)
                {
                    var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", GetResults(accessor, create, member))));
                    actual.Add(prefix + (member ?? "(null)") + " | " + Convert.ToHexString(hash, 0, 8));
                }
            }

            if (Requires.CanCreateCode && !expected.SequenceEqual(actual) && Directory.Exists(GetSourceFolder()))
            {
                File.WriteAllLines(Path.Combine(GetSourceFolder(), "Data", FileName), actual);
            }
            Assert.NotEmpty(expected);
            Assert.Equal(expected, actual);
        }
        private static string GetSourceFolder([CallerFilePath] string path = null) => Path.GetDirectoryName(path);
#endif

        private static List<string> GetMemberNames(Type type, TypeAccessor accessor)
            => type.GetMembers(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Select(x => x.Name)
                .Concat(accessor.GetMembers().Select(x => x.Name)).Concat(new[] { "Missing", "", null }).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();

        /// <summary>
        /// Describes everything that the accessor does for a member, including with values and targets that are the wrong type
        /// </summary>
        private static List<string> GetResults(TypeAccessor accessor, Func<object> create, string member)
        {
            // the recorded results have to be the same everywhere
            var culture = CultureInfo.CurrentCulture;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            try { return GetResultsCore(accessor, create, member); }
            finally { CultureInfo.CurrentCulture = culture; }
        }
        private static List<string> GetResultsCore(TypeAccessor accessor, Func<object> create, string member)
        {
            var results = new List<string>();
            var names = accessor.GetMembers().Select(x => x.Name).ToList();
            Add("members", () => string.Join(",", names));
            Add("supported", () => (accessor.GetMembersSupported, accessor.CreateNewSupported));
            Add("new", () => accessor.CreateNew().GetType());

            foreach (var target in new[] { create(), null, "wrong" })
            {
                Add($"get from {target ?? "null"}", () => accessor[target, member]);
                Add($"try get from {target ?? "null"}", () => (accessor.TryGet(target, member, out var value), Describe(() => value)));
            }

            var values = new object[] { null, 42, 42L, 42M, "text", DayOfWeek.Monday, new DateTime(2027, 1, 2), new[] { 3 }, (5, "y"), new List<object> { 1 }, new List<int>(), new List<string>(),
                new Dictionary<string, List<int?>>(), (Action)(() => { }), new Container.Hidden(), new object() };
            foreach (var value in values)
            {
                var target = create();
                Add($"set to {value ?? "null"}", () => { accessor[target, member] = value; return null; });
                Add($"try set to {value ?? "null"}", () => accessor.TrySet(target, member, value));
                // to check that only this has changed
                foreach (var name in names) Add($"then get {name}", () => accessor[target, name]);
            }
            Add("set on wrong type", () => accessor["wrong", member] = 1);
            Add("set on null", () => accessor[null, member] = 1);
            return results;

            void Add(string what, Func<object> action) => results.Add(what + ": " + Describe(action));
        }

        private static string Describe(Func<object> action)
        {
            try
            {
                var value = action();
                return value is null ? "null" : value is System.Collections.IEnumerable items and not string
                    ? value.GetType() + ": " + string.Join(",", items.Cast<object>()) : value.GetType() + ": " + value;
            }
            // the cast messages can differ in how they describe the types
            catch (Exception ex) when (ex is InvalidCastException or NullReferenceException or ArgumentNullException) { return ex.GetType().Name; }
            catch (Exception ex) { return ex.GetType().Name + ": " + ex.Message.Replace("\r\n", "\n"); }
        }

        [Fact]
        public void DerivedTypeDoesNotUseBaseAccessor()
        {
            Requires.RuntimeCode();
            foreach (var (type, extra) in new[] { (typeof(DerivedWithout), 11), (Container.SecretDerivedType, 2) })
            {
                var accessor = TypeAccessor.Create(type);
                Assert.IsNotAssignableFrom<GeneratedTypeAccessor>(accessor);
                var obj = accessor.CreateNew();
                Assert.IsType(type, obj);
                Assert.Equal(extra, accessor[obj, "Extra"]);
                Assert.Equal(1, accessor[obj, "Value"]);
            }
        }

        [Fact]
        public void BaseAccessorWorksForDerivedObjects()
        {
            var accessor = TypeAccessor.Create(typeof(Base));
            var obj = new Derived();
            Assert.Equal(20, accessor[obj, "Virtual"]);
            Assert.Equal(4, accessor[obj, "Hidden"]); // not the one on Derived
            Assert.Throws<ArgumentOutOfRangeException>(() => accessor[obj, "Extra"]);
            Assert.IsType<Base>(accessor.CreateNew());
            // but this uses the actual type
            Assert.Equal(10, ObjectAccessor.Create((Base)obj)["Extra"]);
        }

        [Fact]
        public void NonPublicAccessIsAtRuntime()
        {
            Requires.RuntimeCode();
            Assert.IsNotAssignableFrom<GeneratedTypeAccessor>(TypeAccessor.Create(typeof(Awkward), true));
            Assert.Same(TypeAccessor.Create(typeof(Awkward)), TypeAccessor.Create(typeof(Awkward), false));
        }

        [Fact]
        public void CanIgnoreCase()
        {
            var accessor = TypeAccessor.Create(typeof(Derived), false, ignoreCase: true);
            var obj = new Derived();
            accessor[obj, "EXTRA"] = 42;
            Assert.Equal(42, obj.Extra);
            Assert.Equal("derived", accessor[obj, "hidden"]);
            Assert.Throws<ArgumentOutOfRangeException>(() => accessor[obj, "missing"]);
            Assert.Throws<ArgumentNullException>(() => accessor[obj, null]);

            accessor = TypeAccessor.Create(typeof(Awkward), false, ignoreCase: true); // has both "name" and "Name"
            Assert.Equal("lower", accessor[new Awkward(), "name"]);
            Assert.Throws<System.Reflection.AmbiguousMatchException>(() => accessor[new Awkward(), "NAME"]);
        }

        private class NotRequested { public int Value { get; set; } = 1; }
        internal class FromTypeOf { public int Value { get; set; } = 1; }
        internal class FromLocal { public int Value { get; set; } = 1; }
        internal class FromTypeArgument { public int Value { get; set; } = 1; }
        internal class FromField { public int Value { get; set; } = 1; }
        private static readonly Type fromField = typeof(FromField);
        internal class FromReader { public int Value { get; set; } = 1; }
        internal class FromObject { public int Value { get; set; } = 1; }

        [Fact]
        public void UsagesAreDetected()
        {
            Assert.IsAssignableFrom<GeneratedTypeAccessor>(TypeAccessor.Create(typeof(FromTypeOf)));
            Assert.IsAssignableFrom<GeneratedTypeAccessor>(TypeAccessor.Create<FromTypeArgument>());
            var fromLocal = typeof(FromLocal);
            Assert.IsAssignableFrom<GeneratedTypeAccessor>(TypeAccessor.Create(fromLocal));
            Assert.IsAssignableFrom<GeneratedTypeAccessor>(TypeAccessor.Create(ComparisonTests.fromField));
            using (var reader = ObjectReader.Create(new[] { new FromReader() }))
            {
                Assert.True(reader.Read());
                Assert.Equal(1, reader.GetInt32(0));
            }
            Assert.Equal(1, ObjectAccessor.Create(new FromObject())["Value"]);

            Assert.IsAssignableFrom<GeneratedTypeAccessor>(TypeAccessor.Create(typeof(FromReader)));
            Assert.IsAssignableFrom<GeneratedTypeAccessor>(TypeAccessor.Create(typeof(FromObject)));
        }

        [Fact]
        public void InaccessibleTypeIsAtRuntime()
        {
            Requires.RuntimeCode();
            var accessor = TypeAccessor.Create(typeof(NotRequested)); // not accessible, or partial
            Assert.IsNotAssignableFrom<GeneratedTypeAccessor>(accessor);
            Assert.Equal(1, accessor[new NotRequested(), "Value"]);
        }
    }
}
