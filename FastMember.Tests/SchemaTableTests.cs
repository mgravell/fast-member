using System;
using System.Data;
using System.Linq;
using FastMember;
using Xunit;

namespace FastMemberTests
{
    public class SchemaTableTests
    {
        public class Row
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public DateTime? When { get; set; }
            public decimal Price { get; set; }
        }

        private static ObjectReader CreateReader() => ObjectReader.Create(
            new[] { new Row { Id = 1, Name = "abc", When = new DateTime(2020, 1, 2), Price = 1.25m }, new Row { Id = 2 } },
            "Id", "Name", "When", "Price");

        [Fact]
        public void DescribesEachColumn()
        {
            using (var reader = CreateReader())
            {
                var rows = reader.GetSchemaTable().Rows.Cast<DataRow>().ToArray();

                Assert.Equal(new[] { 0, 1, 2, 3 }, rows.Select(x => (int)x["ColumnOrdinal"]));
                Assert.Equal(new[] { "Id", "Name", "When", "Price" }, rows.Select(x => (string)x["ColumnName"]));
                Assert.Equal(new[] { typeof(int), typeof(string), typeof(DateTime), typeof(decimal) }, rows.Select(x => (Type)x["DataType"]));
                Assert.Equal(new[] { false, true, true, false }, rows.Select(x => (bool)x["AllowDBNull"]));
            }
        }

        [Fact]
        public void HasColumnsNeededForTableValuedParameters()
        {
            using (var reader = CreateReader())
            {
                var schema = reader.GetSchemaTable();
                Assert.All(schema.Rows.Cast<DataRow>(), x => Assert.Equal(false, x["IsKey"]));
                Assert.All(schema.Rows.Cast<DataRow>(), x => Assert.Equal(DBNull.Value, x["NumericScale"]));

                // without a correct value, SqlClient would silently truncate decimals; see GetSchemaTable
                Assert.False(schema.Columns.Contains("NumericPrecision"));
            }
        }

        [Fact]
        public void CanLoadDataTable()
        {
            var table = new DataTable();
            using (var reader = CreateReader())
            {
                table.Load(reader);
            }

            Assert.Empty(table.PrimaryKey);
            Assert.Equal(new object[] { 1, "abc", new DateTime(2020, 1, 2), 1.25m }, table.Rows[0].ItemArray);
            Assert.Equal(new object[] { 2, DBNull.Value, DBNull.Value, 0m }, table.Rows[1].ItemArray);
        }
    }
}
