using FastMember;
using Xunit;

namespace FastMemberTests
{
    public class ObjectReaderTests
    {
        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        [InlineData(10)]
        public void GetBytesWithNullBufferReturnsFieldLength(int fieldOffset)
        {
            using var reader = ObjectReader.Create(new[] { new { Data = new byte[] { 1, 2, 3, 4 } } });
            Assert.True(reader.Read());

            Assert.Equal(4L, reader.GetBytes(0, fieldOffset, null, 0, 0));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2)]
        [InlineData(10)]
        public void GetCharsWithNullBufferReturnsFieldLength(int fieldOffset)
        {
            using var reader = ObjectReader.Create(new[] { new { Data = "abcd" } });
            Assert.True(reader.Read());

            Assert.Equal(4L, reader.GetChars(0, fieldOffset, null, 0, 0));
        }
    }
}
