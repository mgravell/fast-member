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
            Same<Model>();
            Same<Derived>();
            Same<Struct>();
            Same<ExpandoObject>();
            Assert.NotSame(TypeAccessor.Create<Model>(), TypeAccessor.Create<Derived>());

            static void Same<T>()
            {
                var accessor = TypeAccessor.Create<T>();
                Assert.Same(accessor, TypeAccessor.Create(typeof(T)));
                Assert.Same(accessor, TypeAccessor.Create<T>());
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
