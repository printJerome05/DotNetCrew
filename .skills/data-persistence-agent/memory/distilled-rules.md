# Distilled Rules — `data-persistence-agent`

Curated high-signal EF Core, Dapper, ADO.NET, and SQL engineering rules. Hard budget: **<= 120 lines**.

- **100% Parameterized SQL:** Never concatenate or interpolate user input into SQL strings (`$"SELECT..."`, `"SELECT " &`, or `FromSqlRaw($"...")`). Use EF Core `FromSqlInterpolated` (FormattableString), Dapper anonymous parameter objects, or typed ADO.NET `SqlParameter`.
- **Hybrid .NET Data Split:** Use **EF Core** for transactional writes, aggregate invariants, and schema migrations; use **Dapper** for high-throughput read-only reporting DTOs and complex multi-table joins. Share a single `DbConnection` + `DbTransaction` via `Database.GetDbConnection()` / `GetDbTransaction()` when mixing both in one unit of work.
- **No `AddWithValue` in SQL Server ADO.NET:** Always specify explicit `SqlDbType` and length (`cmd.Parameters.Add("@Code", SqlDbType.NVarChar, 50).Value = code`) to prevent silent `NVARCHAR(4000)` implicit conversions, index scans, and SQL Server plan-cache bloat.
- **Read-Only EF Queries:** Default read-only EF Core queries to `.AsNoTracking()` and project directly to DTOs with `.Select(...)` instead of loading full tracked entity graphs.
- **Prevent Cartesian Explosion:** When loading multiple collection `.Include(...)` navigations in EF Core, use `.AsSplitQuery()` or separate targeted queries so row counts do not multiply across joins.
- **Deterministic Connection Disposal:** Always wrap `SqlConnection`, `SqlCommand`, `SqlDataReader`, and `SqlTransaction` in `using` (C#) or `Using` (VB.NET) blocks to prevent connection-pool exhaustion.
- **Safe `DBNull` Handling:** Check `reader.IsDBNull(ordinal)` or `Convert.IsDBNull(row("Col"))` in both C# and VB.NET before unboxing ADO.NET values; never rely on implicit casts on nullable columns.
- **Currency & Quantity Precision:** Always configure explicit SQL decimal precision (`HasPrecision(18, 4)` / `DECIMAL(18,4)`) for financial and inventory columns; never use `float`/`double`/`REAL`.
- **Concurrency & Deadlock Hygiene:** Add `ROWVERSION` (SQL Server) or `xmin` (PostgreSQL) optimistic concurrency tokens on mutable business aggregates, and acquire multi-row locks in deterministic key order to avoid SQL deadlocks.
- **Zero-Downtime Migrations:** Never call `dbContext.Database.Migrate()` inside multi-instance production web startup paths; ship idempotent SQL scripts or EF Core Migration Bundles using Expand-and-Contract steps.
