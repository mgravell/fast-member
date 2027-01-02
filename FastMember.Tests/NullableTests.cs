#nullable enable
using System.Collections.Generic;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    /// <summary>
    /// Mostly checks that this compiles without warnings, which are errors here
    /// </summary>
    public class NullableTests
    {
        public class Model
        {
            public string Name { get; set; } = "";
            public string? Description { get; set; }
        }

        [Fact]
        public void TypeAccessorAllowsNullValues()
        {
            var accessor = TypeAccessor.Create(typeof(Model));
            var obj = new Model { Description = "abc" };
            accessor[obj, nameof(Model.Description)] = null;
            object? value = accessor[obj, nameof(Model.Description)];
            Assert.Null(value);
            Assert.NotNull(accessor.CreateNew().ToString());
            Assert.Null(accessor.GetMembers()[0].GetAttribute(typeof(OrdinalAttribute), false)?.ToString());
        }

        [Fact]
        public void ObjectAccessorAllowsNullValues()
        {
            var accessor = ObjectAccessor.Create(new Model { Description = "abc" });
            accessor[nameof(Model.Description)] = null;
            Assert.Null(accessor[nameof(Model.Description)]);
            Assert.IsType<Model>(accessor.Target);
        }

        [Fact]
        public void ReaderAllowsNullMembers()
        {
            string[]? members = null; // the same as not specifying any
            IEnumerable<Model> source = new[] { new Model { Name = "abc" } };
            using (var reader = ObjectReader.Create(source, members))
            {
                Assert.True(reader.Read());
                Assert.True(reader.IsDBNull(0));
                Assert.Equal("abc", reader.GetString(1));
            }
        }
    }
}
