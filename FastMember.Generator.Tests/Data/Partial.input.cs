using FastMember;

namespace A.B
{
    partial class Outer
    {
        [GenerateAccessor]
        private partial class Inner
        {
            public int Value { get; set; }
        }
    }

    [GenerateAccessor]
    public partial record struct Pair(int X, int Y);
}
