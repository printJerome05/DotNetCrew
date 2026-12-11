# Distilled Rules — `reporting-printing-agent`

Curated high-signal .NET reporting, PDF, Excel, and printing rules. Hard budget: **<= 120 lines**.

- **Crystal Reports 75-Job Protection:** Always call both `rpt.Close()` and `rpt.Dispose()` inside `Using`/`Finally` on every `ReportDocument` instance and align `<PlatformTarget>` (`x86`/`x64`) with the installed SAP Crystal Runtime.
- **No Server-Side Excel COM Interop:** Use ClosedXML, EPPlus, or MiniExcel inside `using`/`Using` blocks instead of `Microsoft.Office.Interop.Excel` so servers never hang or leak `EXCEL.EXE` processes.
- **Excel/CSV Formula Injection Guard:** Neutralize exported user-text cells starting with `=`, `+`, `-`, `@`, `\t`, or `\r` to prevent spreadsheet formula execution.
- **RDLC Flat DTO Binding:** Bind `ReportDataSource` to flat DTOs or typed `DataTable`s (never EF Core entities with circular navigations) and call `LocalReport.DataSources.Clear()` before re-binding.
- **PrintPreview Pagination Reset:** Always reset page/row counters inside `PrintDocument.BeginPrint` so clicking Print from `PrintPreviewDialog` never outputs blank pages.
- **Explicit Column Widths on Large Exports:** Avoid `AdjustToContents()` on 10,000+ row Excel exports; set fixed column widths and stream asynchronously off the WinForms UI thread.
- **Exact Ledger Precision:** Format invoice/ledger amounts using `Decimal` and explicit `CultureInfo` so printed totals match SQL totals to the exact cent.
