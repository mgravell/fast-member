using System;
using System.Dynamic;
using System.Linq;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    public class TryGetTests
    {
        [GenerateAccessor]
        public class Model
        {
            public int Value { get; set; } = 1;
            public string Field = "abc";
            public int GetOnly { get; } = 2;
            public int SetOnly { set => Value = value; }
            public int PrivateSet { get; private set; } = 3;
            public int this[int index] => index;
        }

        [GenerateAccessor]
        internal class NotPublic : Model { }

        [Theory]
        [InlineData(typeof(Model))]
        [InlineData(typeof(NotPublic))]
        public void OnlyUsesAccessibleMembers(Type type)
        {
            var accessor = TypeAccessor.Create(type);
            var obj = (Model)accessor.CreateNew();

            Assert.True(accessor.TryGet(obj, "Value", out var value));
            Assert.Equal(1, value);
            Assert.True(accessor.TrySet(obj, "Value", 42));
            Assert.Equal(42, obj.Value);
            Assert.True(accessor.TrySet(obj, "Field", null));
            Assert.True(accessor.TryGet(obj, "Field", out value)); // found, but null
            Assert.Null(value);

            Assert.True(accessor.TryGet(obj, "GetOnly", out value));
            Assert.Equal(2, value);
            Assert.False(accessor.TrySet(obj, "GetOnly", 5));
            Assert.False(accessor.TrySet(obj, "PrivateSet", 5));
            Assert.Equal(3, obj.PrivateSet);
            Assert.True(accessor.TrySet(obj, "SetOnly", 43));
            Assert.Equal(43, obj.Value);

            foreach (var name in new[] { "SetOnly", "Missing", "value", "Item", "" })
            {
                value = "before";
                Assert.False(accessor.TryGet(obj, name, out value), name);
                Assert.Null(value);
            }
            foreach (var name in new[] { "Missing", "value", "Item", "" }) Assert.False(accessor.TrySet(obj, name, 1), name);
        }

        [Fact]
        public void OtherProblemsAreExceptions()
        {
            var accessor = TypeAccessor.Create(typeof(Model));
            Assert.Throws<ArgumentNullException>(() => accessor.TryGet(new Model(), null, out _));
            Assert.Throws<ArgumentNullException>(() => accessor.TrySet(new Model(), null, 1));
            Assert.Throws<InvalidCastException>(() => accessor.TryGet("wrong", "Value", out _));
            Assert.Throws<InvalidCastException>(() => accessor.TrySet(new Model(), "Value", "wrong"));
            Assert.Throws<NullReferenceException>(() => accessor.TryGet(null, "Value", out _));
        }

        [Fact]
        public void NonPublic()
        {
            Requires.RuntimeCode();
            var accessor = TypeAccessor.Create(typeof(Model), true);
            var obj = new Model();
            Assert.True(accessor.TrySet(obj, "PrivateSet", 5));
            Assert.Equal(5, obj.PrivateSet);
            Assert.True(accessor.TrySet(obj, "GetOnly", 6)); // via the backing field
            Assert.Equal(6, obj.GetOnly);
            Assert.False(accessor.TryGet(obj, "SetOnly", out _));
        }

        [Fact]
        public void ObjectAccessorAndIgnoreCase()
        {
            var obj = new Model();
            var accessor = ObjectAccessor.Create(obj);
            Assert.True(accessor.TrySet("Value", 42));
            Assert.True(accessor.TryGet("Value", out var value));
            Assert.Equal(42, value);
            Assert.False(accessor.TryGet("VALUE", out _));

            accessor = ObjectAccessor.Create(obj, false, ignoreCase: true);
            Assert.True(accessor.TrySet("VALUE", 43));
            Assert.True(accessor.TryGet("value", out value));
            Assert.Equal(43, value);
            Assert.False(accessor.TrySet("getonly", 1));
            Assert.False(accessor.TryGet("missing", out _));
            Assert.Throws<ArgumentNullException>(() => accessor.TryGet(null, out _));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Expando(bool ignoreCase)
        {
            var obj = new ExpandoObject();
            foreach (var accessor in new[] { ObjectAccessor.Create(obj, false, ignoreCase), ObjectAccessor.Create(new ExpandoObject(), false, ignoreCase) })
            {
                Assert.False(accessor.TryGet("New", out _));
                Assert.True(accessor.TrySet("New", 42));
                Assert.True(accessor.TryGet("New", out var value));
                Assert.Equal(42, value);
                Assert.Equal(ignoreCase, accessor.TryGet("NEW", out _));
            }
            Assert.True(TypeAccessor.Create(typeof(ExpandoObject)).TryGet(obj, "New", out _));
        }

        [Fact]
        public void OtherDynamicObjectsAreNotSupported()
        {
            var accessor = ObjectAccessor.Create(new CustomDynamic());
            Assert.Throws<NotSupportedException>(() => accessor.TryGet("Any", out _));
            Assert.Throws<NotSupportedException>(() => accessor.TrySet("Any", 1));
        }
        private sealed class CustomDynamic : DynamicObject { }

        [Fact]
        public void CustomAccessorUsesMembers()
        {
            var accessor = new CustomAccessor();
            Assert.True(accessor.TryGet(new Model(), "Value", out var value));
            Assert.Equal("from Value", value);
            Assert.False(accessor.TryGet(new Model(), "Missing", out _));
            Assert.False(accessor.TryGet(new Model(), "Item", out _));
            Assert.False(accessor.TrySet(new Model(), "GetOnly", 1));
        }
        private sealed class CustomAccessor : TypeAccessor
        {
            public override object this[object target, string name] { get => "from " + name; set { } }
            public override MemberSet GetMembers() => Create(typeof(Model)).GetMembers();
        }
    }
}
