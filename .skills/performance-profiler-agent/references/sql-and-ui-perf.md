# SQL Execution Plans & WinForms Paint/Layout Performance

## 1. SQL Server & PostgreSQL Query Plan Triage
- **SQL Server:** Run `SET STATISTICS IO, TIME ON;` and inspect **Logical Reads** (the purest signal of missing indexes or table scans, independent of CPU noise) + Execution Plan operators (`Key Lookup`, `Clustered Index Scan`, `Implicit Conversion` warning icon!).
- **PostgreSQL:** Run `EXPLAIN (ANALYZE, BUFFERS)` and inspect `Seq Scan` on large tables, `Rows Removed by Filter`, and `Buffers: shared read` vs `shared hit`.
- **Top 4 Fixes:**
  1. Make `WHERE` predicates **SARGable** (`CreatedAt >= @Start AND CreatedAt < @End` instead of `YEAR(CreatedAt) = 2026`).
  2. Eliminate **Implicit Conversions** (e.g., Dapper/ADO.NET sending `NVARCHAR` against a `VARCHAR` indexed column -> use `DbString { IsAnsi = true }` or explicit `SqlDbType.VarChar`).
  3. Replace deep `OFFSET 50000 ROWS` pagination with **Keyset (Seek) Pagination** (`WHERE (CreatedAt, Id) < (@LastCreatedAt, @LastId)`).
  4. Replace N+1 loops with batched `WHERE Id IN (...)` / TVP / single `JOIN` projection.

## 2. WinForms Layout & Rendering Performance
- **Bulk Control Creation:** Always wrap dynamic control additions in `panel.SuspendLayout()` ... `panel.ResumeLayout(performLayout: true)`.
- **ListBox / ComboBox / TreeView / ListView Bulk Loads:** Wrap in `BeginUpdate()` ... `EndUpdate()` (prevents repainting on every single `.Items.Add()`).
- **DataGridView Speed:**
  - Never use `DataGridViewAutoSizeColumnsMode.AllCells` or `AllCellsExceptHeader` on >1,000 rows; use `DisplayedCells` or explicit widths.
  - Turn on `DoubleBuffered = true` via subclassing and use `VirtualMode = true` for >5,000 rows.
  - Wrap bulk `BindingSource` changes in `RaiseListChangedEvents = false` ... `ResetBindings(false)`.
