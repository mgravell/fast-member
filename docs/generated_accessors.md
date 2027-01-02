# Generated accessors

FastMember normally creates the code for each type at runtime, the first time that you use it. In C# projects, much of this now happens when you compile instead. That makes the first use much quicker, makes access faster, and allows native AOT.

You need the .NET 8 SDK or later to compile, but the result can target any framework. If the code for a type can't be generated, it is created at runtime as before, with the same behaviour.

## Which types are included

Types are detected if they are defined in the same project, and used directly in one of these ways:

```csharp
TypeAccessor.Create<Customer>();
TypeAccessor.Create(typeof(Customer));
ObjectAccessor.Create(customer);
ObjectReader.Create(customers); // and CreateAsync
new ObjectReader(typeof(Customer), customers);
```

Instead of using `typeof` directly, you can also use a local variable or `readonly` field that is initialized with it.

If the type is only known at runtime, or is used from another project, ask for it where it is defined:

```csharp
[GenerateAccessor]
public class Customer { /* ... */ }

// or, for example for a specific generic type
[assembly: GenerateAccessor(typeof(Page<Customer>))]
```

## Turning it off

This is on by default. To only generate the accessors that you ask for with `[GenerateAccessor]`, set this in the project file:

```xml
<PropertyGroup>
  <FastMemberGenerateAccessors>false</FastMemberGenerateAccessors>
</PropertyGroup>
```

Other types are then created at runtime, which doesn't work with native AOT.

## Warnings

| | When | |
|---|---|---|
| `FM0001` | warning | You asked for an accessor with `[GenerateAccessor]`, but it can't be generated; the message says why |
| `FM0002` | suggestion | A type would have a generated accessor if it was `partial` |
| `FM0003` | warning | In a project that uses native AOT, a type has no generated accessor, so will fail when it is used |

If making a type `partial` would help, there is a code fix to do that, which includes any types that contain it.

## Which types are not

These are created at runtime:

- types that are defined in another project or package, unless that project asks for them
- derived types that aren't included themselves; an accessor is never used for a type that derives from the one it was generated for
- private types, unless they (and the types that contain them) are `partial`
- anonymous types, and open generic types
- structs, and types with `init` or `readonly` members, before .NET 8
- anything using non-public access, such as `TypeAccessor.Create(type, true)`

## Trimming and native AOT

Generated accessors work with native AOT, including with `ObjectReader`. Types without one throw `PlatformNotSupportedException`, so use `[GenerateAccessor]` if there is any doubt.

`TypeAccessor.Create<Customer>()`, `TypeAccessor.Create(typeof(Customer))` and `ObjectReader` give no trimming warnings. These do, because the compiler can't tell which members they need:

- `ObjectAccessor.Create`, as it uses the actual type of the object; this is safe if that type has a generated accessor
- non-public access

With native AOT, the code that creates accessors at runtime is trimmed away, along with the dynamic language runtime. `ExpandoObject` still works, but other dynamic objects, and non-public access, throw `PlatformNotSupportedException`.

## Performance

This compares the two on .NET 10:

| | At runtime | Generated |
|---|---|---|
| First use of a type, in a new process | 6.2 ms | 1.4 ms |
| Read a `string` property | 4.7 ns | 0.8 ns |
| Read a property by name, from 30 in turn | 5.1 ns | 4.3 ns |
| Read a row of 4 columns with `ObjectReader` | 37 ns | 17 ns |

The second row is the best case, as the name is a constant. The others are more typical. You can run these yourself, using the `FastMember.Benchmarks` project.
