// properties: EnableAotAnalyzer=true
using System;
using System.Collections.Generic;
using System.Dynamic;
using FastMember;

class Outer
{
    private class Private { public int Value { get; set; } }
    private class PrivateGeneric<T> { public T Value { get; set; } }

    static void Usage(object unknown, Private known, IComparable comparable)
    {
        _ = TypeAccessor.Create(typeof(Private)); // could be partial
        _ = ObjectAccessor.Create(known);
        _ = ObjectReader.Create(new List<Private>());
        _ = TypeAccessor.Create<Private>();

        _ = TypeAccessor.Create(typeof(PrivateGeneric<int>)); // partial doesn't help
        _ = TypeAccessor.Create(typeof(Version)); // from elsewhere
        _ = ObjectReader.Create(new[] { new { Id = 1 } });

        // these are fine, or we can't tell
        _ = TypeAccessor.Create(typeof(ExpandoObject));
        _ = TypeAccessor.Create(typeof(Public));
        _ = ObjectAccessor.Create(unknown);
        _ = ObjectAccessor.Create(comparable);
    }
    static void Generic<T>(IEnumerable<T> source) => ObjectReader.Create(source);
}
public class Public { public int Value { get; set; } }
