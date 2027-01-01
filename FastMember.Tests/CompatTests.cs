using System;
using System.Linq;
using System.Reflection;
using Compat;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    // the Compat.* libraries are compiled against the 1.5.0 packages, but run here against the current code
    public class CompatTests
    {
        public class Row
        {
            public int Id { get; set; }
            public string Name { get; set; }
        }

        [Theory]
        [InlineData(typeof(UnsignedConsumer), "FastMember")]
        [InlineData(typeof(SignedConsumer), "FastMember.Signed")]
        public void ConsumersWereCompiledAgainstV1(Type consumer, string expected)
        {
            var reference = Assert.Single(consumer.Assembly.GetReferencedAssemblies(), x => x.Name.StartsWith("FastMember"));
            Assert.Equal(expected, reference.Name);
            Assert.Equal(new Version(1, 5, 0, 0), reference.Version);
        }

        [Fact]
        public void UnsignedConsumerWorks()
        {
            var row = new Row { Id = 42 };
            Assert.Equal(42, UnsignedConsumer.Read(row, "Id"));
            Assert.Equal(2, UnsignedConsumer.CountColumns(new[] { row }));
        }

        [Fact]
        public void SignedConsumerWorks()
        {
            var row = new Row { Id = 42 };
            Assert.Equal(42, SignedConsumer.Read(row, "Id"));
            Assert.Equal(2, SignedConsumer.CountColumns(new[] { row }));
        }

        [Fact]
        public void AllConsumersShareOneAccessorCache()
        {
            var expected = TypeAccessor.Create(typeof(Row));
            Assert.Same(expected, UnsignedConsumer.GetAccessor(typeof(Row)));
            Assert.Same(expected, SignedConsumer.GetAccessor(typeof(Row)));
        }

        [Fact]
        public void EveryPublicTypeIsForwarded()
        {
            var implementation = typeof(TypeAccessor).Assembly;
            Assert.Equal("FastMember.Signed", implementation.GetName().Name);
            var shim = Assembly.Load("FastMember");
            Assert.Empty(shim.GetName().GetPublicKeyToken() ?? new byte[0]);
            foreach (var type in implementation.GetExportedTypes().Where(x => !x.IsNested))
            {
                Assert.Same(type, shim.GetType(type.FullName));
            }
        }
    }
}
