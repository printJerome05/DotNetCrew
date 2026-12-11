# QuestPDF, ClosedXML / EPPlus & Safe Spreadsheet Exports

## 1. QuestPDF Streaming Pattern (Modern .NET C# & VB.NET)
- Configure `QuestPDF.Settings.License` once at application startup (check Community vs Professional license eligibility).
- Stream directly to `MemoryStream` or `FileStream` / ASP.NET Core `Results.File(bytes, "application/pdf", fileName)` — never concatenate HTML strings into flaky headless-browser PDF hacks when deterministic invoice pagination is needed.
- Always design explicit `Header`, `Content` (repeating table headers across page breaks!), and `Footer` (`Page X of Y` via `text.CurrentPageNumber()` / `text.TotalPages()`).
- Format all currency & quantities with explicit `CultureInfo` and `Decimal` (`MidpointRounding.AwayFromZero` or business-defined rounding) so totals on paper match SQL ledgers to the exact cent.

## 2. ClosedXML / EPPlus (Zero Excel COM Zombies!)
- **Never use `Microsoft.Office.Interop.Excel` on ASP.NET Core / IIS / Windows Services:** Microsoft officially does not support server-side Office Automation; it leaks `EXCEL.EXE` processes and deadlocks under non-interactive service accounts.
- **Always Wrap Workbooks in `using` / `Using`:**
  ```csharp
  using var workbook = new XLWorkbook();
  var ws = workbook.Worksheets.Add("Ledger");
  ws.Cell(1, 1).Value = "Invoice No";
  ws.Cell(1, 2).Value = "Customer";
  ws.Cell(1, 3).Value = "Total";
  ws.Range(1, 1, 1, 3).Style.Font.Bold = true;
  // Write rows with formula-injection neutralization on user strings
  await using var ms = new MemoryStream();
  workbook.SaveAs(ms);
  return ms.ToArray();
  ```
- **Formula Injection (CSV/Excel DDE) Neutralization:** For any user-entered string cell (`CustomerName`, `Notes`, `Address`), prefix with a single quote `'` if the trimmed string starts with `=`, `+`, `-`, `@`, `\t`, or `\r` (or assign via explicit text cell formatting).
- **Large Exports (50,000+ rows):** Avoid `AdjustToContents()` on 100k rows (extremely slow due to font measurement); set explicit column widths and consider streaming writers (`OpenXmlWriter` / `MiniExcel` / `CsvHelper`) to avoid Large Object Heap (LOH) `OutOfMemoryException`.
