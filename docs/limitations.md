# Limitations

## Non-public members

By default, only public fields and properties are available, using their public getters and setters. Passing `true` also includes non-public fields and properties, and the non-public getter or setter of a public property:

```csharp
// public int Id { get; private set; }
var accessor = TypeAccessor.Create(typeof(Customer), true);
accessor[customer, "Id"] = 42;
```

This includes auto-properties that have no setter, and the private members of base types. If names clash, a public member is used in preference to a non-public one, and then the most derived. Explicit interface implementations and static members are not available.

`ObjectReader` only uses public members.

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

Where code can't be created at runtime, such as with native AOT, only types with a [generated accessor](generated_accessors.md) can be used. Non-public access, and dynamic objects other than `ExpandoObject`, are not available.
