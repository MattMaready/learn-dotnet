using System.Collections.Frozen;
using BenchmarkDotNet.Attributes;

namespace L24.Benchmarks;

// Exercise 1a: string.Split vs span parsing.
[MemoryDiagnoser]
public class ParsingBenchmarks
{
    private const string Line = "2026-01-15T10:00:00Z|INFO|OrderService|Order 123 created";

    [Benchmark(Baseline = true)]
    public string SplitLevel() => Line.Split('|')[1];

    [Benchmark]
    public string SpanLevel()
    {
        var span = Line.AsSpan();
        var rest = span[(span.IndexOf('|') + 1)..];
        return rest[..rest.IndexOf('|')].ToString();
    }
}

// Exercise 1b: "contains" on three collection types, at three sizes.
[MemoryDiagnoser]
public class LookupBenchmarks
{
    private List<string> _list = [];
    private HashSet<string> _hashSet = [];
    private FrozenSet<string> _frozenSet = FrozenSet<string>.Empty;
    private string _target = "";

    [Params(10, 1_000, 100_000)]
    public int Size { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var items = Enumerable.Range(0, Size).Select(i => $"SKU-{i:000000}").ToList();
        _list = items;
        _hashSet = [.. items];
        _frozenSet = items.ToFrozenSet();
        _target = items[^1];   // worst case for the list: the last element
    }

    [Benchmark(Baseline = true)] public bool List() => _list.Contains(_target);
    [Benchmark] public bool HashSet() => _hashSet.Contains(_target);
    [Benchmark] public bool FrozenSet() => _frozenSet.Contains(_target);
}

// Exercise 1c: a LINQ chain vs a hand-written loop.
[MemoryDiagnoser]
public class LinqVsLoopBenchmarks
{
    private readonly int[] _numbers = Enumerable.Range(0, 10_000).ToArray();

    [Benchmark(Baseline = true)]
    public List<int> Linq() => _numbers.Where(n => n % 3 == 0).Select(n => n * 2).ToList();

    [Benchmark]
    public List<int> Loop()
    {
        var result = new List<int>(_numbers.Length / 3 + 1);
        foreach (var n in _numbers)
        {
            if (n % 3 == 0) result.Add(n * 2);
        }
        return result;
    }
}
