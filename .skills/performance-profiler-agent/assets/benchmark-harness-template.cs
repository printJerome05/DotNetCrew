// Copy into .skills/performance-profiler-agent/scratch/ when running BenchmarkDotNet microbenchmarks
// Run with: dotnet run -c Release
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

[MemoryDiagnoser]
public class HotPathBenchmarks
{
    [Params(100, 10_000)]
    public int Count { get; set; }

    private string[] _inputs = [];

    [GlobalSetup]
    public void Setup()
    {
        _inputs = Enumerable.Range(0, Count).Select(i => $"SKU-{i:D6}:129.95").ToArray();
    }

    [Benchmark(Baseline = true)]
    public decimal Baseline_Split()
    {
        decimal sum = 0m;
        foreach (var line in _inputs)
        {
            var parts = line.Split(':');
            sum += decimal.Parse(parts[1]);
        }
        return sum;
    }

    [Benchmark]
    public decimal Optimized_Span()
    {
        decimal sum = 0m;
        foreach (var line in _inputs)
        {
            var span = line.AsSpan();
            int idx = span.IndexOf(':');
            sum += decimal.Parse(span[(idx + 1)..]);
        }
        return sum;
    }
}
