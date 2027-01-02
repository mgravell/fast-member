# Upgrading to 2.0

Your code probably doesn't need to change, but it does need to be recompiled.

## There is now one package, and it is strong-named

In 1.x there were two packages: `FastMember`, and `FastMember.Signed`, which was strong-named. From 2.0, `FastMember` is strong-named, and `FastMember.Signed` is no longer updated.

- **If you use `FastMember`**, update it and recompile.
- **If you use `FastMember.Signed`**, replace it with `FastMember` and recompile. The namespace, types and key are the same.

### Libraries that were compiled against 1.x

| Compiled against | .NET and .NET Core | .NET Framework |
|---|---|---|
| `FastMember` 1.x | works with 2.0 | needs to be recompiled; a binding redirect can't help, because the old assembly had no strong name |
| `FastMember.Signed` 1.x | keeps using 1.x, alongside 2.0 | keeps using 1.x, alongside 2.0 |

If a library brings in `FastMember.Signed`, and you also use `FastMember`, the compiler reports that types such as `TypeAccessor` exist in both (`CS0433`). To fix that, hide the old one from your own code:

```xml
<PackageReference Include="FastMember.Signed" Version="1.5.0" ExcludeAssets="compile" />
```

The assembly version will stay at 2.0.0.0 for every 2.x release, so later updates won't need binding redirects.

## Behaviour changes

- `ObjectReader` checks the columns when it is created. It throws if you name a member that doesn't exist, or if the type has no members to use as columns, such as `long` or `object`. Before, this failed later, or silently gave you no data.
- `ObjectReader` no longer includes indexers as columns.
- `Member.CanRead` and `Member.CanWrite` work for fields, rather than throwing `NotSupportedException`.
- Properties that have a setter but no getter can be written.
- `TypeAccessor.Create(type, true)` and `ObjectAccessor.Create(obj, true)` include private, internal and protected fields and properties, and `GetMembers` lists them. Before, they only allowed the non-public accessors of public properties.

## Generated accessors

Accessors are now [generated when you compile](generated_accessors.md) where possible. You don't need to change anything, but you can [turn it off](generated_accessors.md#turning-it-off).

## Nullable reference types

The library now has nullable annotations. If your project uses them, expect new warnings where you use a value without checking it, because any member might be null:

```csharp
string name = (string)accessor[obj, "Name"]; // warning
string? name = (string?)accessor[obj, "Name"];
```

## Target frameworks

The packages target .NET Framework 4.6.1, .NET Standard 2.0, .NET 8 and .NET 10. The .NET Core 2.0 build has gone, and older versions of .NET Core and .NET now use the .NET Standard 2.0 build.
