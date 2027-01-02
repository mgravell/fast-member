using System;
using FastMember;

public class Local { public int Id { get; set; } }
public class Field { public int Id { get; set; } }
public class TypeArgument { public int Id { get; set; } }
public class NotReadOnly { public int Id { get; set; } }
public class FromMethod { public int Id { get; set; } }

static class Program
{
    private static readonly Type field = typeof(Field);
    private static Type notReadOnly = typeof(NotReadOnly);
    private static Type Method() => typeof(FromMethod);

    static void Main()
    {
        var local = typeof(Local);
        _ = TypeAccessor.Create(local);
        _ = new ObjectReader(Program.field, new Field[0]);

        _ = TypeAccessor.Create<TypeArgument>();

        // not followed
        _ = TypeAccessor.Create(notReadOnly);
        _ = TypeAccessor.Create(Method());
        Type unknown = Method();
        _ = TypeAccessor.Create(unknown);
    }
    static TypeAccessor Generic<T>() => TypeAccessor.Create<T>();
}
