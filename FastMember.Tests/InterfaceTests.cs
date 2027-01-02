using System;
using FastMember;
using Xunit;

[assembly: GenerateAccessor(typeof(FastMemberTests.InterfaceTests.IPublic<int>))]
[assembly: GenerateAccessor(typeof(FastMemberTests.InterfaceTests.IPublic<FastMemberTests.InterfaceTests.PrivateType>))]
[assembly: GenerateAccessor(typeof(FastMemberTests.InterfaceTests.Implementation<int>))]
[assembly: GenerateAccessor(typeof(FastMemberTests.InterfaceTests.Implementation<FastMemberTests.InterfaceTests.PrivateType>))]

namespace FastMemberTests
{
    public class InterfaceTests
    {
        [Theory]
        [InlineData(typeof(IPublic<int>), typeof(Implementation<int>))]
        [InlineData(typeof(IPublic<PrivateType>), typeof(Implementation<PrivateType>))]
        [InlineData(typeof(IInternal), typeof(Implementation<int>))]
        [InlineData(typeof(IPrivate), typeof(Implementation<int>))]
        public void CanAccessMembersViaInterface(Type interfaceType, Type implementationType)
        {
            var obj = Activator.CreateInstance(implementationType, nonPublic: true);
            var accessor = TypeAccessor.Create(interfaceType);

            accessor[obj, "Value"] = 42;
            Assert.Equal(42, accessor[obj, "Value"]);
            Assert.Equal("Value", Assert.Single(accessor.GetMembers()).Name);
            Assert.False(accessor.CreateNewSupported);
        }

        [Fact]
        public void CanReadSequenceOfInternalInterface()
        {
            var source = new IInternal[] { new Implementation<int> { Value = 1 }, new Implementation<int> { Value = 2 } };
            using (var reader = ObjectReader.Create(source))
            {
                Assert.True(reader.Read());
                Assert.Equal(1, reader["Value"]);
                Assert.True(reader.Read());
                Assert.Equal(2, reader["Value"]);
                Assert.False(reader.Read());
            }
        }

        public interface IPublic<T>
        {
            int Value { get; set; }
        }

        internal interface IInternal
        {
            int Value { get; set; }
        }

        [GenerateAccessor]
        internal interface IPrivate
        {
            int Value { get; set; }
        }

        internal class Implementation<T> : IPublic<T>, IInternal, IPrivate
        {
            public int Value { get; set; }
        }

        internal class PrivateType { }
    }
}
