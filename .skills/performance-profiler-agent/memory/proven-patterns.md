# Proven Patterns — `performance-profiler-agent`

## Zero-Allocation CSV / Delimited Line Parser (`ReadOnlySpan<char>`)
Use `span.Slice(...)` + `decimal.TryParse(slice, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)` to parse 1M-row financial imports with `0 B` heap allocation per line instead of `line.Split(',')`.
