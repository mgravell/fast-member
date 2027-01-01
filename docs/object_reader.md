# Using ObjectReader

`ObjectReader` presents a sequence of objects as a `DbDataReader`, with a column for each member. The objects are read one at a time, so the sequence doesn't need to be in memory.

## Loading a DataTable

```csharp
var table = new DataTable();
using (var reader = ObjectReader.Create(customers))
{
    table.Load(reader);
}
```

## Bulk copy

```csharp
using (var bcp = new SqlBulkCopy(connection))
using (var reader = ObjectReader.Create(customers, "Id", "Name"))
{
    bcp.DestinationTableName = "Customers";
    bcp.ColumnMappings.Add("Id", "Id");
    bcp.ColumnMappings.Add("Name", "Name");
    bcp.WriteToServer(reader);
}
```

**The column mappings matter.** Without them, `SqlBulkCopy` matches columns by position, not by name. If the members are in a different order from the table's columns, values end up in the wrong columns, or fail with a confusing conversion error.

## Asynchronous sources

On .NET 8 and later, `CreateAsync` reads from an `IAsyncEnumerable<T>`, without blocking a thread while it waits for each item:

```csharp
using (var bcp = new SqlBulkCopy(connection))
await using (var reader = ObjectReader.CreateAsync(GetCustomersAsync(), "Id", "Name"))
{
    bcp.DestinationTableName = "Customers";
    bcp.ColumnMappings.Add("Id", "Id");
    bcp.ColumnMappings.Add("Name", "Name");
    await bcp.WriteToServerAsync(reader, cancellationToken);
}
```

This reader only supports `ReadAsync`. Anything that uses `Read`, such as `DataTable.Load` or `WriteToServer`, throws `NotSupportedException`.

## Table-valued parameters

You can pass an `ObjectReader` to SQL Server as a table-valued parameter:

```csharp
using (var reader = ObjectReader.Create(customers, "Id", "Name"))
{
    var param = command.Parameters.Add("@customers", SqlDbType.Structured);
    param.TypeName = "dbo.CustomerList";
    param.Value = reader;
    command.ExecuteNonQuery();
}
```

Columns are matched **by position**, so list the members in the same order as the columns in the table type.

**`decimal` and enum members don't work this way.** For a `decimal`, SQL Server's client needs to know the precision and scale, and fails with "Column 'NumericPrecision' does not belong to table". Load the reader into a `DataTable` first, as above, and pass that as the value instead. For an enum, expose a property of the underlying type.

## Choosing the columns

Pass the member names that you want, in the order that you want them. If you don't pass any, you get every public field and property except indexers, ordered by `[Ordinal]` and then by name:

```csharp
public class Customer
{
    [Ordinal(0)]
    public int Id { get; set; }

    [Ordinal(1)]
    public string Name { get; set; }
}
```

Members without `[Ordinal]` come before those with it, so it is best to use it on all of them or none.

## Things to know

- `null` is reported as `DBNull.Value`.
- The columns come from the declared type of the sequence. A `List<object>` has no columns, whatever it contains, so it throws `InvalidOperationException`. In that case, use the constructor that takes a type: `new ObjectReader(typeof(Customer), list)`.
- It needs objects with members, so a list of `int` or `string` won't work. Wrap the values first: `values.Select(x => new { Value = x })`.
