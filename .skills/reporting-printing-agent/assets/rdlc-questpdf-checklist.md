# Reporting & Export Pre-Ship Checklist (`reporting-printing-agent`)

- [ ] Flat report DTO / typed DataTable used (no EF Core entity cycles passed into RDLC/Crystal).
- [ ] All monetary/quantity fields use `Decimal` with explicit culture formatting matching database totals.
- [ ] Crystal `ReportDocument` calls `.Close()` AND `.Dispose()` in `Using`/`Finally`; `x86`/`x64` runtime matches `<PlatformTarget>`.
- [ ] Excel exports use ClosedXML/EPPlus/MiniExcel inside `using`/`Using` (zero server-side Excel COM Interop) and sanitize `=`, `+`, `-`, `@` formula prefixes.
- [ ] `PrintDocument` resets page/row cursor in `BeginPrint` and disposes `Font`/`Brush` in `PrintPage`.
- [ ] Large reports (>25k rows) stream asynchronously off the WinForms UI thread with cancellation support.
