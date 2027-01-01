using FastMember;

public class Base
{
    public int Same { get; set; }
    public virtual int Virtual { get; set; }
}

[GenerateAccessor]
public class Derived : Base
{
    public new string Same;
    public override int Virtual { get => 1; }
}

public interface IBase { int Value { get; set; } }

[GenerateAccessor]
public interface IDerived : IBase { int Other { get; } }
