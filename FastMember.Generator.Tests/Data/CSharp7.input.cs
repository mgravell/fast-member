// langversion: 7.3
using FastMember;

class Foo
{
    public int Id { get; set; }
    public object Value { get; set; }

    static object Get(Foo foo) => TypeAccessor.Create(typeof(Foo))[foo, "Id"];
}
