# RDLC, Crystal Reports & WinForms `PrintDocument` Reference

## 1. RDLC (`LocalReport` / `ReportViewerCore.WinForms`)
- **Flat DTO Projection First:** Feed `ReportDataSource` a clean, flat `IReadOnlyList<InvoiceLineReportDto>` (or strongly-typed `DataTable`) rather than passing EF Core navigation graphs directly—EF Core proxy/circular references break RDLC serialization.
- **Always Reset & Clear Sources Before Re-Binding:**
  ```vbnet
  ReportViewer1.LocalReport.DataSources.Clear()
  ReportViewer1.LocalReport.ReportEmbeddedResource = "MyApp.Reports.InvoiceReport.rdlc"
  ReportViewer1.LocalReport.DataSources.Add(New ReportDataSource("InvoiceLines", lines))
  ReportViewer1.LocalReport.SetParameters(New ReportParameter("CompanyName", companyName))
  ReportViewer1.RefreshReport()
  ```
- **Embedded Resource Pitfall:** Verify the `.rdlc` file has `<EmbeddedResource Include="Reports\InvoiceReport.rdlc" />` and remember VB.NET `<RootNamespace>` prefixes embedded resource names automatically!
- **Headless Server PDF Rendering:** `LocalReport.Render("PDF")` works without launching a WinForms window, letting ASP.NET Core / Windows Services generate identical RDLC PDFs on Windows hosts.

## 2. Crystal Reports (Avoiding the 75-Job Crash & Bitness Failures)
- **Mandatory Close + Dispose Pattern (VB.NET & C#):**
  ```vbnet
  Using rpt As New ReportDocument()
      Try
          rpt.Load(reportPath)
          rpt.SetDataSource(dataTable)
          rpt.ExportToDisk(ExportFormatType.PortableDocFormat, pdfPath)
      Finally
          rpt.Close()
      End Try
  End Using
  ```
  Crystal Reports tracks unmanaged print jobs internally; relying on GC finalizers causes the dreaded 75-job crash after ~30–75 prints.
- **Platform Alignment:** Match `<PlatformTarget>x86</PlatformTarget>` or `x64` strictly to the installed SAP Crystal Reports Runtime engine (`CRRuntime_32bit` vs `CRRuntime_64bit`).

## 3. WinForms `PrintDocument` Multi-Page & PrintPreview Safety
- **Reset State in `BeginPrint`:** `PrintPreviewDialog` runs `PrintPage` once to build the preview, and runs it a **second time** when the user clicks Print! If you don't reset `_currentRowIndex = 0` inside `BeginPrint`, the physical printout comes out completely blank!
- **Dispose GDI+ Objects:** Never allocate `New Font(...)` or `New SolidBrush(...)` inside `PrintPage` without `Using` blocks—printing a 200-page ledger leaks thousands of GDI handles.
- **Thermal Receipt Printers (58mm / 80mm):** Keep line widths deterministic (32 chars for 58mm, 42–48 chars for 80mm with monospaced `Consolas`/`Courier New` or direct ESC/POS commands) and run print spooling off the UI thread when fetching receipt data from SQL.
