using System.Collections.Generic;
using FastMember;

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; }
    public decimal? Balance;
    public List<Order> Orders { get; } = new();
    public int Version { get; private set; }
}
public class Order
{
    public int Id { get; init; }
    public readonly int Line;
}
public struct Point { public int X, Y; }

static class Program
{
    static void Main()
    {
        var accessor = TypeAccessor.Create(typeof(Customer)); // used twice, generated once
        _ = TypeAccessor.Create(typeof(Customer), false);
        _ = ObjectReader.Create(new List<Order>());
        _ = ObjectAccessor.Create(new Point());
    }
}
