using System;
using System.Collections.Generic;
using System.Dynamic;
using FastMember;

[assembly: GenerateAccessor(typeof(List<int>))]
[assembly: GenerateAccessor(typeof(Open<>))]

public class Open<T> { public T Value { get; set; } }

class Outer { [GenerateAccessor] private class Private { public int Value { get; set; } } }

[GenerateAccessor] public ref struct RefStruct { public int Value { get; set; } }

[GenerateAccessor] public class Dynamic : DynamicObject { }

[GenerateAccessor] public class ObsoleteMember { [Obsolete("gone", true)] public int Value { get; set; } }

[GenerateAccessor] file class FileLocal { public int Value { get; set; } }

public class GenericInit<T> { public T Value { get; init; } }

static class Program
{
    // none of these can be generated either, but nobody asked for them to be, so there is no warning
    static void Main()
    {
        _ = TypeAccessor.Create(typeof(string));
        _ = TypeAccessor.Create(typeof(GenericInit<int>));
        _ = ObjectReader.Create(new[] { new { Id = 1 } });
        _ = TypeAccessor.Create(typeof(Program2), true);
    }
    static void Generic<T>(IEnumerable<T> source) => ObjectReader.Create(source);
    public class Program2 { public int Value { get; set; } }
}
