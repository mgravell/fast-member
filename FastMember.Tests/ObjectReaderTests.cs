using System.Data;
using System.Linq;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    public class ObjectReaderTests
    {
        public class WithIndexer
        {
            public int Id { get; set; }
            public string this[int index] { get => null; set { } }
            public string Name { get; set; }
        }

        [Fact]
        public void IndexersAreNotColumns()
        {
            using var reader = ObjectReader.Create(new[] { new WithIndexer { Id = 42, Name = "abc" } });
            var table = new DataTable();
            table.Load(reader);

            Assert.Equal(new[] { "Id", "Name" }, table.Columns.Cast<DataColumn>().Select(x => x.ColumnName));
            Assert.Equal(new object[] { 42, "abc" }, Assert.Single(table.Rows.Cast<DataRow>()).ItemArray);
        }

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
