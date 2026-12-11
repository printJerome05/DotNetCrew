# Distilled Rules — `performance-profiler-agent`

Curated high-signal .NET profiling, allocation, SQL plan, and UI performance rules. Hard budget: **<= 120 lines**.

- **Measure Before Changing Code:** Always establish a Release-mode baseline (`BenchmarkDotNet` with `[MemoryDiagnoser]`, `dotnet-counters`, or SQL `STATISTICS IO`) before applying optimizations, and prove the delta afterward.
- **Zero Regex Re-Creation:** Cache compiled `Regex` instances in `static`/`Shared` fields or use C# `[GeneratedRegex]` source generators.
- **Eliminate Loop Allocations:** Replace string concatenation inside loops with pre-sized `StringBuilder`, parse text with `ReadOnlySpan<char>`, and pool transient `byte[]` buffers via `ArrayPool<byte>.Shared`.
- **Avoid Large Object Heap (LOH) Spikes:** Stream payloads >= 85,000 bytes instead of materializing multi-MB `MemoryStream.ToArray()` buffers that trigger Gen2 GC pauses.
- **No Premature `.ToList()`:** Keep LINQ chains deferred until the single final projection/enumeration to avoid redundant intermediate list allocations.
- **SQL Plan First:** Check logical reads, SARGable date predicates, implicit `NVARCHAR` vs `VARCHAR` conversions, and Keyset pagination before tuning C# micro-code around a slow DB call.
- **WinForms Grid & Layout Discipline:** Never use `AutoSizeColumnsMode.AllCells` on >1,000 rows; wrap bulk UI updates in `SuspendLayout()`/`ResumeLayout()` and `BeginUpdate()`/`EndUpdate()`.
