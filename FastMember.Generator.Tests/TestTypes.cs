using System;
using System.Collections.Generic;
using FastMember;

[assembly: GenerateAccessor(typeof(FastMember.Generator.Tests.Types.Generic<int>))]
[assembly: GenerateAccessor(typeof(FastMember.Generator.Tests.Types.Generic<string>))]
[assembly: GenerateAccessor(typeof(GlobalType))]

[Obsolete] public class GlobalType { public int Value { get; set; } }

namespace FastMember.Generator.Tests.Types
{
    [GenerateAccessor]
    public class Simple
    {
        public int Number { get; set; } = 1;
        public int? Nullable { get; set; } = 2;
        public string Text { get; set; } = "abc";
        public object Object { get; set; } = 3.0;
        public dynamic Dynamic { get; set; } = "dynamic";
        public List<dynamic> Dynamics { get; set; }
        public DayOfWeek Enum { get; set; } = DayOfWeek.Friday;
        public DateTime Date { get; set; } = new DateTime(2027, 1, 1);
        public int[] Array { get; set; } = { 1, 2 };
        public (int Id, string Name) Tuple { get; set; } = (1, "x");
        public Dictionary<string, List<int?>> Nested { get; set; }
        public Action Delegate { get; set; }
        public decimal Field = 4;
        public volatile int VolatileField = 5;
        public static int Static { get; set; }
        public const int Constant = 6;
        public event EventHandler Event;
    }

    [GenerateAccessor]
    public class Awkward
    {
        public int GetOnly { get; } = 1;
        public int Computed => 2;
        public int PrivateSet { get; private set; } = 3;
        public int ProtectedGet { protected get; set; } = 4;
        public int WriteOnly { set => Computed2 = value; }
        public int Computed2 = 5;
        private int Private { get; set; }
        internal int Internal { get; set; }
        protected int Protected;
        public int @class { get; set; } = 6;
        public int @record = 7;
        public string Ünicode { get; set; } = "ü";
        public int this[int index] => index;
        [Obsolete("warning")] public int Obsolete { get; set; } = 8;
        private int refValue = 9;
        public ref int Ref => ref refValue;
        public ref readonly int RefReadOnly => ref refValue;
        public int Throws { get => throw new InvalidTimeZoneException("get"); set => throw new InvalidTimeZoneException("set"); }
        public string name { get; set; } = "lower";
        public string Name { get; set; } = "upper";
    }

    [GenerateAccessor]
    public struct MutableStruct
    {
        public int Value { get; set; }
        public string Field;
        public int Increment { get => ++Value; }
        public int? Nullable { get; set; }
    }

    [GenerateAccessor] public class Empty { }
    [GenerateAccessor] public abstract class Abstract { public int Value { get; set; } public abstract string Overridden { get; set; } }
    [GenerateAccessor] public class NoDefaultConstructor { public NoDefaultConstructor(int value) => Value = value; public int Value { get; set; } }
    [GenerateAccessor] public class PrivateConstructor { private PrivateConstructor() { } public static object Create() => new PrivateConstructor(); public int Value { get; set; } }
    [GenerateAccessor] internal class Internal { public int Value { get; set; } = 1; internal class Nested { public int Value { get; set; } = 2; } }
    [GenerateAccessor] public class ThrowingConstructor { public ThrowingConstructor() => throw new InvalidTimeZoneException("ctor"); }

    public class Generic<T>
    {
        public T Value { get; set; }
        public List<T> List { get; set; } = new List<T>();
    }

    // note that only some of these have their own accessor
    [GenerateAccessor]
    public class Base
    {
        public int Value { get; set; } = 1;
        public virtual int Virtual { get; set; } = 2;
        public virtual int PartlyOverridden { get; set; } = 3;
        public int Hidden { get; set; } = 4;
        public int HiddenByField { get; set; } = 5;
        public int HiddenByMethod { get; set; } = 6;
        public string FieldHiddenByProperty = "base";
    }
    [GenerateAccessor]
    public class Derived : Base
    {
        public int Extra { get; set; } = 10;
        public override int Virtual { get; set; } = 20;
        public override int PartlyOverridden { get => 30; }
        public new string Hidden { get; set; } = "derived";
        public new string HiddenByField = "derived";
        public new void HiddenByMethod() { }
        public new int FieldHiddenByProperty { get; set; } = 40;
    }
    public class DerivedWithout : Base { public int Extra { get; set; } = 11; }
    [GenerateAccessor] public class DerivedAgain : DerivedWithout { public int More { get; set; } = 12; }

    public partial class Container
    {
        [GenerateAccessor]
        private partial class Secret
        {
            public int Value { get; set; } = 1;
            public Hidden Other { get; set; } = new Hidden();
        }
        private class SecretDerived : Secret { public int Extra { get; set; } = 2; }
        internal class Hidden { }
        [GenerateAccessor] private partial struct SecretStruct { public int Value { get; set; } }

        public static Type SecretType => typeof(Secret);
        public static Type SecretDerivedType => typeof(SecretDerived);
        public static Type SecretStructType => typeof(SecretStruct);
    }
    [GenerateAccessor] public partial class @partial { public int Value { get; set; } = 1; }

    public interface IBase { int BaseValue { get; set; } int Shared { get; } }
    [GenerateAccessor] public interface IDerived : IBase { string DerivedValue { get; set; } new string Shared { get; } }
    public class Implementation : IDerived
    {
        public int BaseValue { get; set; } = 1;
        public string DerivedValue { get; set; } = "a";
        int IBase.Shared => 2;
        string IDerived.Shared => "b";
    }

#if NET
    [GenerateAccessor]
    public class Modern
    {
        public int Init { get; init; } = 1;
        public string InitText { get; init; } = "a";
        public readonly int ReadOnly = 2;
        public readonly string ReadOnlyText = "b";
    }
    [GenerateAccessor] public class DerivedModern : Modern { }
    [GenerateAccessor] public class Required { public required int Value { get; set; } public required string Text { get; init; } }
    [GenerateAccessor] public struct ReadOnlyFields { public readonly int Value; public int Init { get; init; } public ReadOnlyFields(int value) => Value = value; }
    [GenerateAccessor] public partial record Record(int Id, string Name) { public Record() : this(1, "a") { } }
    [GenerateAccessor] public partial record struct RecordStruct(int Id, string Name);
    [GenerateAccessor] public class Experiments { [System.Diagnostics.CodeAnalysis.Experimental("TEST001")] public int Value { get; set; } = 1; }
#endif
}
