using System;
using System.Collections;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using FastMember;

// "cold RefEmit" or "cold Generated": the cost of the very first use in a process, including JIT, so run it several times
if (args.Length == 2 && args[0] == "cold")
{
    var implementation = Enum.Parse<Implementation>(args[1]);
    var obj = new Small { Name = "abc" };
    var watch = Stopwatch.StartNew();
    var accessor = Accessors.Create(implementation, typeof(Small));
    accessor[obj, "Id"] = 42;
    _ = accessor[obj, "Name"];
    Console.WriteLine(watch.Elapsed.TotalMilliseconds);
    return;
}

BenchmarkSwitcher.FromAssembly(typeof(AccessorBenchmarks).Assembly).Run(args);

[GenerateAccessor]
public class Small
{
    public int Id { get; set; }
    public string Name { get; set; }
    public DateTime Created { get; set; }
    public decimal Amount { get; set; }
}

[GenerateAccessor]
public struct SmallStruct
{
    public int Id { get; set; }
    public string Name { get; set; }
    public DateTime Created { get; set; }
    public decimal Amount { get; set; }
}

// the names are deliberately similar
[GenerateAccessor]
public class Large
{
    public string Column01 { get; set; } public string Column02 { get; set; } public string Column03 { get; set; } public string Column04 { get; set; } public string Column05 { get; set; }
    public string Column06 { get; set; } public string Column07 { get; set; } public string Column08 { get; set; } public string Column09 { get; set; } public string Column10 { get; set; }
    public string Column11 { get; set; } public string Column12 { get; set; } public string Column13 { get; set; } public string Column14 { get; set; } public string Column15 { get; set; }
    public string Column16 { get; set; } public string Column17 { get; set; } public string Column18 { get; set; } public string Column19 { get; set; } public string Column20 { get; set; }
    public string Column21 { get; set; } public string Column22 { get; set; } public string Column23 { get; set; } public string Column24 { get; set; } public string Column25 { get; set; }
    public string Column26 { get; set; } public string Column27 { get; set; } public string Column28 { get; set; } public string Column29 { get; set; } public string Column30 { get; set; }
}

// not public, so at runtime this needs a DynamicMethod rather than a type
[GenerateAccessor]
internal class NotPublic
{
    public int Id { get; set; }
    public string Name { get; set; }
}

public enum Implementation { RefEmit, Generated }

public static class Accessors
{
    private static readonly MethodInfo createRuntime = typeof(TypeAccessor).GetMethod("CreateNew", BindingFlags.Static | BindingFlags.NonPublic, null, [typeof(Type), typeof(bool)], null);
    private static readonly MethodInfo createGenerated = typeof(GeneratedTypeAccessor).GetMethod("TryCreate", BindingFlags.Static | BindingFlags.NonPublic);

    /// <summary>Always creates a new accessor, unlike TypeAccessor.Create</summary>
    public static TypeAccessor Create(Implementation implementation, Type type)
        => (TypeAccessor)(implementation == Implementation.RefEmit ? createRuntime.Invoke(null, [type, false]) : createGenerated.Invoke(null, [type]))
        ?? throw new InvalidOperationException("No accessor");
}

[MemoryDiagnoser]
public class AccessorBenchmarks
{
    [Params(Implementation.RefEmit, Implementation.Generated)]
    public Implementation Implementation { get; set; }

    private TypeAccessor small, smallStruct, large, notPublic;
    private readonly Small smallObj = new() { Id = 1, Name = "abc", Created = DateTime.Today, Amount = 12.5M };
    private readonly object structObj = new SmallStruct { Id = 1, Name = "abc" };
    private readonly Large largeObj = new() { Column29 = "abc" };
    private readonly NotPublic notPublicObj = new() { Name = "abc" };
    private readonly object boxed = 42;
    private string[] largeNames;

    [GlobalSetup]
    public void Setup()
    {
        small = Accessors.Create(Implementation, typeof(Small));
        smallStruct = Accessors.Create(Implementation, typeof(SmallStruct));
        large = Accessors.Create(Implementation, typeof(Large));
        notPublic = Accessors.Create(Implementation, typeof(NotPublic));
        largeNames = large.GetMembers().Select(x => x.Name).ToArray();
    }

    [Benchmark] public object GetString() => small[smallObj, "Name"];
    [Benchmark] public object GetInt32() => small[smallObj, "Id"];
    [Benchmark] public void SetString() => small[smallObj, "Name"] = "def";
    [Benchmark] public void SetInt32() => small[smallObj, "Id"] = boxed;
    [Benchmark] public object GetFromStruct() => smallStruct[structObj, "Name"];
    [Benchmark] public void SetOnStruct() => smallStruct[structObj, "Name"] = "def";
    [Benchmark] public object GetNotPublic() => notPublic[notPublicObj, "Name"];
    [Benchmark] public object CreateNew() => small.CreateNew();

    [Benchmark(OperationsPerInvoke = 30)]
    public object GetAllFromLarge()
    {
        object last = null;
        foreach (var name in largeNames) last = large[largeObj, name];
        return last;
    }
}

/// <summary>The cost of the first use of each type</summary>
[MemoryDiagnoser]
public class CreateBenchmarks
{
    [Params(Implementation.RefEmit, Implementation.Generated)]
    public Implementation Implementation { get; set; }

    private readonly Small small = new() { Name = "abc" };
    private readonly Large large = new() { Column01 = "abc" };

    [Benchmark] public object CreateAndUseSmall() => Accessors.Create(Implementation, typeof(Small))[small, "Name"];
    [Benchmark] public object CreateAndUseLarge() => Accessors.Create(Implementation, typeof(Large))[large, "Column01"];
}

/// <summary>Reads every value, as bulk copy does</summary>
[MemoryDiagnoser]
public class ReaderBenchmarks
{
    private const int Rows = 10_000;

    [Params(Implementation.RefEmit, Implementation.Generated)]
    public Implementation Implementation { get; set; }

    private readonly Small[] rows = Enumerable.Range(0, Rows).Select(i => new Small { Id = i, Name = "abc", Created = DateTime.Today, Amount = i }).ToArray();

    [GlobalSetup]
    public void Setup()
    {
        // ObjectReader uses the cached accessor, so replace it
        var cache = (Hashtable)typeof(TypeAccessor).GetField("publicAccessorsOnly", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        cache[typeof(Small)] = Accessors.Create(Implementation, typeof(Small));
    }

    [Benchmark(OperationsPerInvoke = Rows)]
    public int ReadRow()
    {
        using var reader = ObjectReader.Create(rows, "Id", "Name", "Created", "Amount");
        var values = new object[reader.FieldCount];
        int count = 0;
        while (reader.Read()) count += reader.GetValues(values);
        return count;
    }
}
