using System;
using System.Linq;
using System.Reflection;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    public unsafe class NonPublicMemberTests
    {
#pragma warning disable CS0169, CS0414, CS0649 // unused, or never assigned
        public class Base
        {
            private int basePrivate = 1;
            private int shared = 2;
            protected virtual string Overridden => "base";
            public int Public { get; set; } = 3;
            public int GetShared() => shared;
        }

        public class Derived : Base, IExplicit
        {
            private int shared = 4;
            private int Private { get; set; } = 5;
            internal int Internal { get; set; } = 6;
            protected int Protected { get; private set; } = 7;
            private int GetOnly { get; } = 8;
            protected override string Overridden => "derived";
            private static int Static = 9;
            private int this[int index] => index;
            int IExplicit.Explicit => 10;
            private void* pointer;
        }

        private struct PrivateStruct
        {
            private int value;
            public PrivateStruct(int value) => this.value = value;
        }

        public interface IExplicit { int Explicit { get; } }
#pragma warning restore CS0169, CS0414, CS0649

        private static readonly string[] nonPublicNames = { "basePrivate", "GetOnly", "Internal", "Overridden", "Private", "Protected", "shared" };

        [Theory]
        [InlineData("basePrivate", 1)]
        [InlineData("shared", 4)]
        [InlineData("Private", 5)]
        [InlineData("Internal", 6)]
        [InlineData("Protected", 7)]
        [InlineData("GetOnly", 8)]
        public void CanReadAndWrite(string name, int expected)
        {
            var obj = new Derived();
            var accessor = TypeAccessor.Create(typeof(Derived), true);
            Assert.Equal(expected, accessor[obj, name]);
            accessor[obj, name] = 42;
            Assert.Equal(42, accessor[obj, name]);
            Assert.Equal(42, ObjectAccessor.Create(obj, true)[name]);
            Assert.Equal(2, obj.GetShared()); // the base field of the same name

            Assert.Throws<ArgumentOutOfRangeException>(() => TypeAccessor.Create(typeof(Derived))[obj, name]);
        }

        [Fact]
        public void UsesMostDerivedOverride()
            => Assert.Equal("derived", TypeAccessor.Create(typeof(Derived), true)[new Derived(), "Overridden"]);

        [Fact]
        public void MembersMatchWhatIsAccessible()
        {
            var obj = new Derived();
            var accessor = TypeAccessor.Create(typeof(Derived), true);
            var names = accessor.GetMembers().Select(x => x.Name).ToList();
            Assert.Equal(nonPublicNames.Concat(new[] { "Public" }).OrderBy(x => x, StringComparer.InvariantCulture), names);
            foreach (var name in names) Assert.NotNull(accessor[obj, name]);

            Assert.Equal("Public", Assert.Single(TypeAccessor.Create(typeof(Derived)).GetMembers()).Name);
            using (var reader = ObjectReader.Create(new[] { obj })) Assert.Equal(1, reader.FieldCount);
        }

        [Fact]
        public void CanAccessPrivateStruct()
        {
            object obj = new PrivateStruct(1);
            var accessor = TypeAccessor.Create(typeof(PrivateStruct), true);
            Assert.Equal(1, accessor[obj, "value"]);
            accessor[obj, "value"] = 2;
            Assert.Equal(2, accessor[obj, "value"]);
        }

        [Fact]
        public void CanInspectFrameworkTypes()
        {
            foreach (var type in new[] { typeof(Exception), typeof(string), typeof(Uri), typeof(Version), typeof(System.Data.DataTable), typeof(System.Threading.Thread) })
            {
                var accessor = TypeAccessor.Create(type, true);
                Assert.NotEmpty(accessor.GetMembers());
            }
            Assert.Equal(3, TypeAccessor.Create(typeof(string), true)["abc", "Length"]);
        }
    }
}
