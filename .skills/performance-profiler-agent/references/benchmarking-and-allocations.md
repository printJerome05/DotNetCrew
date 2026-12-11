# BenchmarkDotNet, Runtime Counters & Allocation Tuning

## 1. BenchmarkDotNet Rules (Avoiding Bogus Measurements)
1. **Always run `-c Release`** (Debug disables JIT inlining, bounds-check elimination, and dead-code removal).
2. **Always attach `[MemoryDiagnoser]`** — cutting allocations from 4 MB to 0 B often matters more in production than a 10% CPU micro-tweak because it eliminates Gen2 GC pauses under concurrency.
3. **Consume return values** (return the computed result from `[Benchmark]` methods so the JIT does not optimize away the entire loop!).
4. **Parameterize realistic sizes** (`[Params(100, 10_000)]`) so `O(N^2)` regressions show up immediately.

## 2. Live `dotnet-counters` Diagnostic Signals

| Counter (`System.Runtime`) | Healthy Baseline | Red Flag & Root Cause |
| :--- | :--- | :--- |
| `% Time in GC` | `< 5%` | `> 15%` = severe allocation churn or LOH fragmentation |
| `Gen 2 GC Count` | Near zero / steady | Climbing steadily = LOH `byte[]`/`string` churn or memory leak |
| `ThreadPool Queue Length` | `0`–`5` | Growing queue = ThreadPool starvation from sync-over-async (`.Result`/`.Wait()`) |
| `Exception Count` | `0` in steady state | Exceptions used for control flow (e.g., `int.Parse` inside hot loops instead of `TryParse`) |

## 3. High-Leverage C# & VB.NET Allocation Fixes
- **Regex:** Replace `new Regex(pattern)` inside methods with C# `[GeneratedRegex(...)]` or a `Private Shared ReadOnly` compiled regex field in VB.NET.
- **String building in loops:** Replace `s += item` / `s &= item` inside loops with `StringBuilder` pre-sized to expected capacity.
- **Streaming over `byte[]`:** Avoid `MemoryStream.ToArray()` on multi-MB exports or uploads—pipe directly to `HttpResponse.Body` or `FileStream` (`CopyToAsync`).
- **Collections:** Pre-size `new List<T>(expectedCount)` / `new Dictionary<K,V>(expectedCount)` when cardinality is known, and use `CollectionsMarshal.AsSpan(list)` only inside tight C# internal hot loops when proven by profiling.
- **Avoid Boxing:** In VB.NET/C#, never store value types (`Integer`, `Decimal`, `Struct`) in non-generic `ArrayList`/`Hashtable` or pass value types to `String.Format`/`Object` overloads inside tight loops.
