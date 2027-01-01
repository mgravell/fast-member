# Limitations

## Non-public members

By default, only public fields and properties are available, using their public getters and setters. Passing `true` also allows the non-public getter or setter of a **public** property:

```csharp
// public int Id { get; private set; }
var accessor = TypeAccessor.Create(typeof(Customer), true);
accessor[customer, "Id"] = 42;
```

This includes auto-properties that have no setter. Fields and properties that are themselves private, internal or protected are not available.

## Structs

A struct is copied when it is converted to `object`, so this changes a copy, and the original is unaffected:

```csharp
accessor[point, "X"] = 42; // point is unchanged
```

To keep the change, box the value yourself first:

```csharp
object boxed = point;
accessor[boxed, "X"] = 42;
point = (Point)boxed;
```

## Dynamic objects

Members of dynamic objects can be read and written, but not listed: `GetMembersSupported` is `false`, and `GetMembers` throws `NotSupportedException`. `ObjectReader` therefore needs the member names to be given explicitly.

## Ahead-of-time compilation

FastMember generates code at runtime, so it doesn't work where that isn't possible, such as native AOT, iOS and Unity IL2CPP. For bulk copy with native AOT, see [Dapper.AOT](https://aot.dapperlib.dev/bulkcopy).
