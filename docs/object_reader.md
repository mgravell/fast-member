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

## Choosing the columns

Pass the member names that you want, in the order that you want them. If you don't pass any, you get every public field and property, ordered by `[Ordinal]` and then by name:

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
- The columns come from the declared type of the sequence. A `List<object>` has no columns, whatever it contains. In that case, use the constructor that takes a type: `new ObjectReader(typeof(Customer), list)`.
- It needs objects with members, so a list of `int` or `string` won't work. Wrap the values first: `values.Select(x => new { Value = x })`.
