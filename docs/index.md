# FastMember

<img src="assets/fastmember.svg" alt="" width="128" height="128" align="right">

FastMember reads and writes the fields and properties of .NET objects when you only know their names at runtime. Reflection can do this too, but it is comparatively slow. FastMember generates the access code once per type, and then reuses it.

It can also present a sequence of objects as an `IDataReader`, which is useful for `SqlBulkCopy` and `DataTable`.

```
dotnet add package FastMember
```

```csharp
var accessor = TypeAccessor.Create(typeof(Customer));
accessor[customer, "Name"] = "Fred";
```

## Topics

- [Getting started](getting_started.md): reading and writing members by name
- [Using `ObjectReader`](object_reader.md): bulk copy, and choosing and ordering columns
- [Generated accessors](generated_accessors.md): faster startup and access, and native AOT
- [Limitations](limitations.md): non-public members, structs, dynamic objects and AOT
- [Upgrading to 2.0](upgrading.md): what changed in the packages

Release notes are [on GitHub](https://github.com/mgravell/fast-member/releases). The original idea is described [on my blog](https://blog.marcgravell.com/2012/01/playing-with-your-member.html).
