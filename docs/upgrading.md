# Upgrading to 2.0

There are two packages, as before. You can stay with the one that you already use, and your code doesn't need to change.

## The packages now share their types

In 1.x, `FastMember` and `FastMember.Signed` were separate copies of the same code, with different types. From 2.0, `FastMember.Signed` contains the code, and `FastMember` forwards to it. If your application uses one and a library uses the other, they now work with the same types.

`FastMember` is still not strong-named, so that libraries compiled against 1.x can load it on .NET Framework.

## .NET Framework

Libraries compiled against `FastMember.Signed` 1.x need a binding redirect to 2.0.0.0. This is usually generated for you when you build an application. If you maintain it by hand:

```xml
<dependentAssembly>
  <assemblyIdentity name="FastMember.Signed" publicKeyToken="9e8f22703bef9a29" culture="neutral" />
  <bindingRedirect oldVersion="0.0.0.0-2.0.0.0" newVersion="2.0.0.0" />
</dependentAssembly>
```

The assembly version will stay at 2.0.0.0 for every 2.x release, so later updates won't need another change.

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
