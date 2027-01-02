using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FastMember.Generator.Tests.Types;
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
            yield return (typeof(PrivateConstructor), () => Activator.CreateInstance(typeof(PrivateConstructor), true));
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
            var (type, create) = GetCases().Single(x => x.Type.ToString() == name);
            TypeAccessor generated = TypeAccessor.Create(type), runtime = CreateRuntime(type);
            Assert.IsAssignableFrom<GeneratedTypeAccessor>(generated);
            Assert.IsNotAssignableFrom<GeneratedTypeAccessor>(runtime);

            Assert.Equal(runtime.GetMembersSupported, generated.GetMembersSupported);
            Assert.Equal(runtime.GetMembers().Select(x => x.Name), generated.GetMembers().Select(x => x.Name));
            Assert.Equal(runtime.CreateNewSupported, generated.CreateNewSupported);
            Same("new", () => runtime.CreateNew().GetType(), () => generated.CreateNew().GetType());

            var names = type.GetMembers(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Select(x => x.Name)
                .Concat(runtime.GetMembers().Select(x => x.Name)).Concat(new[] { "Missing", "", null }).Distinct().ToList();

            // including values that are the wrong type
            var values = new object[] { null, 42, 42L, 42M, "text", DayOfWeek.Monday, DateTime.MaxValue, new[] { 3 }, (5, "y"), new List<object> { 1 }, new List<int>(), new List<string>(),
                new Dictionary<string, List<int?>>(), (Action)(() => { }), new Container.Hidden(), new object() };
            foreach (var member in names)
            {
                object one = create(), two = create(); // separate objects, as a getter can have side effects
                Same($"get {member}", () => runtime[one, member], () => generated[two, member]);
                foreach (var target in new object[] { null, "wrong" })
                {
                    Same($"get {member} on {target ?? "null"}", () => runtime[target, member], () => generated[target, member]);
                }
                foreach (var value in values)
                {
                    // separate objects, to check that exactly the same changes are made
                    object first = create(), second = create();
                    Same($"set {member} = {value}", () => Set(runtime, first), () => Set(generated, second));
                    foreach (var other in runtime.GetMembers().Select(x => x.Name))
                    {
                        Same($"get {other} after set {member} = {value}", () => runtime[first, other], () => runtime[second, other]);
                    }

                    object Set(TypeAccessor accessor, object target) { accessor[target, member] = value; return null; }
                }
                Same($"set {member} on wrong type", () => runtime["wrong", member] = 1, () => generated["wrong", member] = 1);
                Same($"set {member} on null", () => runtime[null, member] = 1, () => generated[null, member] = 1);
            }

            void Same(string what, Func<object> expected, Func<object> actual)
            {
                string x = Describe(expected), y = Describe(actual);
                Assert.True(x == y, $"{what}\nruntime:   {x}\ngenerated: {y}");
            }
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
            catch (Exception ex) { return ex.GetType().Name + ": " + ex.Message; }
        }

        [Fact]
        public void DerivedTypeDoesNotUseBaseAccessor()
        {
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
        internal class FromField { public int Value { get; set; } = 1; }
        private static readonly Type fromField = typeof(FromField);
        internal class FromReader { public int Value { get; set; } = 1; }
        internal class FromObject { public int Value { get; set; } = 1; }

        [Fact]
        public void UsagesAreDetected()
        {
            Assert.IsAssignableFrom<GeneratedTypeAccessor>(TypeAccessor.Create(typeof(FromTypeOf)));
            var fromLocal = typeof(FromLocal);
            Assert.IsAssignableFrom<GeneratedTypeAccessor>(TypeAccessor.Create(fromLocal));
            Assert.IsAssignableFrom<GeneratedTypeAccessor>(TypeAccessor.Create(ComparisonTests.fromField));
            using (var reader = ObjectReader.Create(new[] { new FromReader() }))
            {
                Assert.True(reader.Read());
                Assert.Equal(1, reader.GetInt32(0));
            }
            Assert.Equal(1, ObjectAccessor.Create(new FromObject())["Value"]);
            Assert.Equal(1, TypeAccessor.Create(typeof(NotRequested))[new NotRequested(), "Value"]); // not accessible, or partial

            foreach (var (type, expected) in new[] { (typeof(FromReader), true), (typeof(FromObject), true), (typeof(NotRequested), false) })
            {
                Assert.Equal(expected, TypeAccessor.Create(type) is GeneratedTypeAccessor);
            }
        }
    }
}
