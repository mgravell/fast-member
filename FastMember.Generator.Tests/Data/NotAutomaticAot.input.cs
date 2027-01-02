// properties: FastMemberGenerateAccessors=False EnableAotAnalyzer=true
using System.Dynamic;
using FastMember;

[assembly: GenerateAccessor(typeof(RequestedGeneric<int>))]

public class NotRequested { public int Value { get; set; } }
[GenerateAccessor]
public class Requested { public int Value { get; set; } }
public class RequestedGeneric<T> { public T Value { get; set; } }
partial class Outer
{
    private class Private { public int Value { get; set; } }
    [GenerateAccessor]
    private partial class RequestedPrivate { public int Value { get; set; } }

    static void Usage(NotRequested obj)
    {
        _ = TypeAccessor.Create<NotRequested>();
        _ = ObjectAccessor.Create(obj);
        _ = ObjectReader.Create(new[] { obj });
        _ = TypeAccessor.Create<RequestedGeneric<string>>(); // not the one that was requested
        _ = TypeAccessor.Create<Private>();

        _ = TypeAccessor.Create<Requested>();
        _ = TypeAccessor.Create<RequestedGeneric<int>>();
        _ = TypeAccessor.Create<RequestedPrivate>();
        _ = TypeAccessor.Create<ExpandoObject>();
    }
}
