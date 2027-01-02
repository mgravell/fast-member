# Getting started

Everything here is in the `FastMember` namespace, and uses this type:

```csharp
public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; }
}
```

## Many objects of one type

Use `TypeAccessor` when you are working with lots of objects of the same type:

```csharp
var accessor = TypeAccessor.Create<Customer>(); // or TypeAccessor.Create(type)
string name = "Name"; // known only at runtime

foreach (var customer in customers)
{
    Console.WriteLine(accessor[customer, name]);
    accessor[customer, name] = "updated";
}
```

Accessors are cached, so calling `Create` again for the same type is cheap.

## One object

Use `ObjectAccessor` to wrap a single object. This also works with dynamic objects, such as `ExpandoObject`:

```csharp
var wrapped = ObjectAccessor.Create(customer);
wrapped["Name"] = "Fred";
Console.WriteLine(wrapped["Name"]);
```

## Names and values

- Names are case-sensitive by default. Use `TypeAccessor.Create(type, false, ignoreCase: true)` to also find names that differ only by case; an exact match always wins. If there are several matches but none is exact, you get `AmbiguousMatchException`.
- An unknown name throws `ArgumentOutOfRangeException`. Use `TryGet` and `TrySet` if the name might not exist, or might not be readable or writable; these return `false` instead.
- Values are not converted. Assigning an `int` to a `decimal` property throws `InvalidCastException`, for example.

## Listing the members

```csharp
foreach (var member in accessor.GetMembers())
{
    Console.WriteLine($"{member.Name}: {member.Type}");
}
```

`Member` can also tell you about attributes, using `IsDefined` and `GetAttribute`.

## Creating objects

If the type is a class with a public parameterless constructor, the accessor can create instances:

```csharp
if (accessor.CreateNewSupported)
{
    var customer = (Customer)accessor.CreateNew();
}
```
