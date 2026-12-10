# Production Database Migration Safety Checklist (`Expand -> Backfill -> Contract`)

Review every EF Core, FluentMigrator, DbUp, or raw SQL schema change against this checklist before committing migrations or handing off to `devops-release-agent`:

---

## 1. Backward Compatibility During Rolling Deployments (`Expand` Phase)
- [ ] **No Destructive Single-Step Renames or Drops:** Columns/tables still referenced by currently running `v1` app pods are **not** dropped or renamed (`sp_rename` / `RenameColumn`) in the same release as the `v2` application code.
- [ ] **New Columns Are Safe for Existing `INSERT`s:** Every new column is either `NULL`-able or specifies a non-volatile constant `DEFAULT` that performs a metadata-only DDL operation (`SQL Server Enterprise / Azure SQL`, `PostgreSQL 11+`).
- [ ] **Explicit Precision on Financial & Quantity Types:** Every monetary column specifies `DECIMAL(19, 4)` (or project standard) and every fractional quantity specifies `DECIMAL(18, 6)`—zero `FLOAT` or un-sized `DECIMAL` (`DECIMAL(18, 0)` trap in raw SQL!).

---

## 2. Locking, Indexing & Large-Table Safety
- [ ] **Online / Concurrent Index Creation:** Indexes on tables with `> 100,000` rows use `ONLINE = ON` (SQL Server / Azure SQL) or `CREATE INDEX CONCURRENTLY` with `suppressTransaction: true` (PostgreSQL).
- [ ] **Every Foreign Key Is Indexed:** Newly added Foreign Key columns have a supporting B-Tree index so parent updates/deletes and child `JOIN`s never trigger full table scans.
- [ ] **Throttled Data Backfills:** Data migrations affecting `> 10,000` rows run in batched loops (`TOP (5000)` / `LIMIT 5000`) rather than a single monolithic `UPDATE` that bloats the transaction log and escalates to a full table lock (`TABLOCK`).
- [ ] **Global Query Filter Alignment:** Multi-tenant (`TenantId`) and soft-delete (`IsDeleted`) columns are included in new composite/filtered indexes.

---

## 3. Execution & Rollback Readiness
- [ ] **Zero Startup `Database.Migrate()` Calls:** Migration execution is decoupled from `Program.cs` web startup via `dotnet ef migrations script --idempotent` or an **EF Core Migration Bundle** (`efbundle`).
- [ ] **Verified `Down()` / Rollback Script:** A tested rollback script exists in `./scratch/` (or migration `Down()`) and has been checked for accidental data destruction.
- [ ] **Static Risk Scan Passed:** `scripts/Scan-DataLayerRisks.ps1` reports `0` findings across all modified `.cs`, `.vb`, and `.sql` files.
