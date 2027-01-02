using System.Dynamic;
using System.Linq;
using System.Threading.Tasks;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    public class GenericCreateTests
    {
        [GenerateAccessor]
        public class Model { public int Value { get; set; } }
        [GenerateAccessor]
        public class Derived : Model { public int Other { get; set; } }
        [GenerateAccessor]
        public struct Struct { public int Value { get; set; } }
        [GenerateAccessor]
        public class Concurrent { public int Value { get; set; } }

        [Fact]
        public void IsTheSameAccessor()
        {
            Same(TypeAccessor.Create<Model>(), TypeAccessor.Create(typeof(Model)), TypeAccessor.Create<Model>());
            Same(TypeAccessor.Create<Derived>(), TypeAccessor.Create(typeof(Derived)), TypeAccessor.Create<Derived>());
            Same(TypeAccessor.Create<Struct>(), TypeAccessor.Create(typeof(Struct)), TypeAccessor.Create<Struct>());
            Same(TypeAccessor.Create<ExpandoObject>(), TypeAccessor.Create(typeof(ExpandoObject)), TypeAccessor.Create<ExpandoObject>());
            Assert.NotSame(TypeAccessor.Create<Model>(), TypeAccessor.Create<Derived>());

            static void Same(TypeAccessor first, TypeAccessor fromType, TypeAccessor second)
            {
                Assert.Same(first, fromType);
                Assert.Same(first, second);
            }
        }

        [Fact]
        public void ReadsAndWrites()
        {
            var accessor = TypeAccessor.Create<Derived>();
            var obj = new Derived();
            accessor[obj, "Value"] = 1;
            accessor[obj, "Other"] = 2;
            Assert.Equal(1, obj.Value);
            Assert.Equal(2, accessor[obj, "Other"]);
        }

        [Fact]
        public void OnlyHasPublicMembers()
        {
            Requires.RuntimeCode();
            var nonPublic = TypeAccessor.Create(typeof(Model), true);
            Assert.NotSame(nonPublic, TypeAccessor.Create<Model>());
        }

        [Fact]
        public void ConcurrentFirstUse()
        {
            var accessors = new TypeAccessor[64];
            Parallel.For(0, accessors.Length, i => accessors[i] = TypeAccessor.Create<Concurrent>());
            Assert.Single(accessors.Distinct());
        }
    }
}
