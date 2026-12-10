# Relational Indexing, SARGability, Concurrency, Deadlocks & Zero-Downtime Migrations

## Table of Contents
1. [Composite Index Design: Key Order, `INCLUDE` Covering & Filtered Indexes](#1-composite-index-design-key-order-include-covering--filtered-indexes)
2. [SARGable Predicates vs. Index-Killing Antipatterns](#2-sargable-predicates-vs-index-killing-antipatterns)
3. [Decimal Precision, Date/Time & Primary Key Standards](#3-decimal-precision-datetime--primary-key-standards)
4. [Optimistic Concurrency (`ROWVERSION` / `xmin`) vs. Pessimistic Locking](#4-optimistic-concurrency-rowversion--xmin-vs-pessimistic-locking)
5. [Eliminating Deadlocks Scientifically](#5-eliminating-deadlocks-scientifically)
6. [Zero-Downtime Expand-Contract Migrations Across RDBMS Engines](#6-zero-downtime-expand-contract-migrations-across-rdbms-engines)

---

## 1. Composite Index Design: Key Order, `INCLUDE` Covering & Filtered Indexes

Follow the **ESR (Equality -> Sort -> Range)** rule (or Equality -> Range depending on sort selectivity) when ordering columns in a composite B-Tree index:

1. **Equality Predicates First (`=`):** `TenantId`, `Status`, `CustomerId` narrow the B-Tree immediately to a contiguous slice.
2. **Sort or High-Selectivity Range Next (`ORDER BY` / `>=`, `<`):** Once a range predicate (`PlacedAtUtc >= @Start`) appears in the key list, subsequent key columns can no longer be used for pure B-Tree index seeks—only residual filtering! If a query filters `WHERE TenantId = @T AND Status = @S ORDER BY PlacedAtUtc DESC OFFSET 0 ROWS FETCH NEXT 25 ROWS ONLY`, indexing `(TenantId, Status, PlacedAtUtc DESC)` satisfies both the seek **and** the sort with zero `Sort` operator spill to `tempdb`!
3. **`INCLUDE` Covering Columns:** Attach non-filtered `SELECT` projection columns (`TotalAmount`, `OrderNumber`) via `INCLUDE (...)` so the engine performs a pure **Index Seek** with zero expensive **Key Lookups** back to the clustered index.
4. **Filtered / Partial Indexes:** For skewed distributions (e.g., 98% of orders are `Completed`, 2% are `PendingRetry`), create a filtered index (`WHERE Status = 1 AND IsDeleted = 0`) that stays tiny in buffer pool RAM. (Note: in SQL Server, ensure `SET QUOTED_IDENTIFIER ON` and include filtered columns or literal constants cleanly so parameterized plans match.)

```sql
-- SQL Server / PostgreSQL Covering + Filtered Index Example
CREATE NONCLUSTERED INDEX IX_OutboxMessages_PendingDispatch
ON dbo.OutboxMessages (NextAttemptUtc ASC, Id ASC)
INCLUDE (PayloadType, PayloadJson, AttemptCount)
WHERE ProcessedAtUtc IS NULL;
```

---

## 2. SARGable Predicates vs. Index-Killing Antipatterns

A predicate is **SARGable** (*Search ARGument ABLE*) only when the indexed column stands bare on one side of the comparison operator without function wrapping or implicit casts:

| Non-SARGable Antipattern (Full Index Scan) | SARGable Rewrite (Index Seek) |
| :--- | :--- |
| `WHERE YEAR(InvoiceDate) = 2026 AND MONTH(InvoiceDate) = 4` | `WHERE InvoiceDate >= '2026-04-01' AND InvoiceDate < '2026-05-01'` |
| `WHERE CAST(CreatedAtUtc AS DATE) = @TargetDate` | `WHERE CreatedAtUtc >= @StartUtc AND CreatedAtUtc < @NextDayUtc` |
| `WHERE COALESCE(StatusCode, 'NEW') = 'NEW'` | `WHERE StatusCode = 'NEW' OR StatusCode IS NULL` |
| `WHERE LOWER(Email) = LOWER(@Email)` (SQL Server CI collation) | Use case-insensitive collation (`SQL_Latin1_General_CP1_CI_AS`), normalized `EmailNormalized` column, or PostgreSQL `citext` / expression index `CREATE INDEX ON users (LOWER(email))` |
| `WHERE OrderNumber LIKE '%-9942'` (Leading wildcard) | Store parsed `SequenceSuffix` in an indexed column or use trigram (`pg_trgm`) / full-text index |
| `WHERE Amount * 1.10 > 1000` | `WHERE Amount > (1000.0 / 1.10)` |

---

## 3. Decimal Precision, Date/Time & Primary Key Standards

- **Financial & Quantity Columns:**
  - Currency / Ledger Balances: `DECIMAL(19, 4)` (GAAP / four-decimal intermediate rounding safety).
  - Unit Quantities / Exchange Rates / Weights: `DECIMAL(18, 6)`.
  - Never use `FLOAT` or `REAL` (`double`/`float`) for money, tax rates, or stock quantities.
- **Temporal Columns:**
  - Store instants in UTC (`datetimeoffset(7)` or `datetime2(7)` in SQL Server; `timestamptz` in PostgreSQL).
  - Store calendar dates (birthdays, invoice due dates, holidays) as pure `DATE` (`DateOnly` in `.NET 8+`) so timezone shifts never move a due date backward by one day!
- **Clustered Index & `Guid` Fragmentation:**
  - Random `Guid.NewGuid()` (`NEWID()`) clustered keys shatter B-Tree pages with ~50% page splits on heavy `INSERT` tables.
  - In `.NET 9 / .NET 10`, generate time-ordered UUIDv7 via **`Guid.CreateVersion7()`** (or `SequentialGuidValueGenerator` in EF Core on `.NET 8`, or `BIGINT IDENTITY` clustered key + unique nonclustered `PublicId UNIQUEIDENTIFIER`).

---

## 4. Optimistic Concurrency (`ROWVERSION` / `xmin`) vs. Pessimistic Locking

### Optimistic Concurrency (Default for Human Edit Screens)
Prevents "lost updates" when Clerk A and Clerk B open the same record simultaneously without holding open database locks across user think-time:
- **SQL Server:** Add `RowVersion ROWVERSION NOT NULL` (`byte[]` decorated with `[Timestamp]` or `.IsRowVersion()` in EF Core). Every `UPDATE` emits `WHERE Id = @p0 AND RowVersion = @p1`; if `0` rows match, EF Core throws `DbUpdateConcurrencyException`.
- **PostgreSQL:** Map PostgreSQL's built-in system column `xmin` via `.UseXminAsConcurrencyToken()` (`Npgsql`).
- **SQLite / MySQL / Oracle:** Maintain an explicit `Version INT NOT NULL DEFAULT 1` or `ConcurrencyStamp` GUID rotated on every write (`IsConcurrencyToken()`).

### Pessimistic Locking (Required for Balance Deductions & Job Claiming)
When two concurrent API calls check `if (wallet.Balance >= 50)` under `READ COMMITTED`, both read `Balance = 50` and both deduct `50`, driving the balance to `-50`!
- **SQL Server:** Read the row inside the transaction with `WITH (UPDLOCK, HOLDLOCK)` (or perform an atomic conditional `UPDATE dbo.Wallets SET Balance = Balance - @Amt WHERE WalletId = @Id AND Balance >= @Amt` checking `rowsAffected == 1`!).
- **PostgreSQL / MySQL / Oracle:** Use `SELECT ... FOR UPDATE` (or `FOR UPDATE SKIP LOCKED` when worker pods claim pending outbox/queue rows concurrently without blocking one another).

---

## 5. Eliminating Deadlocks Scientifically

Deadlocks happen when Transaction 1 locks Resource A then waits for Resource B, while Transaction 2 locks Resource B then waits for Resource A (or when two transactions both hold `Shared (S)` locks under `RepeatableRead`/`Serializable` and both try to escalate to `Exclusive (X)` locks on the same key/page!).

1. **Deterministic Lock Ordering:** When updating multiple rows in a batch (e.g., transferring funds between two accounts or deducting inventory across 5 SKUs), **always sort IDs ascending in `.NET` (`items.OrderBy(x => x.SkuId)`) before touching the database** so every concurrent transaction acquires row locks in the exact same sequence!
2. **Replace `S -> X` Lock Conversion Deadlocks with `UPDLOCK`:** Taking an `Update (U)` lock upfront on the initial `SELECT` serializes competing writers cleanly instead of letting two transactions acquire incompatible `S` locks that neither can upgrade to `X`.
3. **Eliminate Foreign-Key Unindexed Scans:** Deleting or updating a parent primary key scans every referencing child table that lacks an index on its Foreign Key column! **Always index every Foreign Key column.**
4. **Keep Transactions Short & Purely Database-Bound:** Never make HTTP/gRPC calls, send SMTP emails, or render PDFs while a `SqlTransaction` / `IDbContextTransaction` is open! Use the **Transactional Outbox** pattern instead.

---

## 6. Zero-Downtime Expand-Contract Migrations Across RDBMS Engines

Renaming a column (`sp_rename` / `RenameColumn`) or adding a `NOT NULL` column without a default in a single deployment breaks running application nodes during rolling updates! Use **Expand -> Migrate/Dual-Write -> Contract**:

| Phase | Database Action | Application Action | Rollback Safety |
| :--- | :--- | :--- | :--- |
| **Phase 1: Expand** | Add new nullable column/table, create indexes concurrently (`ONLINE = ON` in SQL Server Enterprise/Azure SQL; `CREATE INDEX CONCURRENTLY` in PostgreSQL) | Old v1 nodes continue running unaffected; deploy v2 code that writes to **both** old & new columns | Instant v2 -> v1 app rollback with zero data loss |
| **Phase 2: Backfill** | Backfill historical rows in small throttled batches (`TOP (5000)` loop with brief pause) so transaction logs never balloon and table locks never escalate (`> 5,000` locks triggers SQL Server lock escalation!) | Switch v2 reads to prefer the new column | Safe and resumable |
| **Phase 3: Contract** | Add `NOT NULL` constraint (`WITH NOCHECK` + `CHECK CONSTRAINT` validation in steps on huge tables) and drop obsolete column in a later release | Remove dual-write legacy fallback code | Clean final schema |

### Cross-Engine DDL Nuances
- **PostgreSQL:** `CREATE INDEX CONCURRENTLY` cannot run inside a transaction block (`migrationBuilder.Sql("...", suppressTransaction: true)` in EF Core!). Adding a column with a constant non-volatile `DEFAULT` is instantaneous metadata-only in PostgreSQL 11+ and SQL Server Enterprise.
- **MySQL / MariaDB:** DDL statements (`ALTER TABLE`) cause an **implicit `COMMIT`** of any active transaction! Keep DDL migrations strictly separate from DML data-fix transactions, and specify `ALGORITHM=INSTANT` or `ALGORITHM=INPLACE, LOCK=NONE` where supported.
- **SQLite:** Does not support `ALTER COLUMN` directly; EF Core rebuilds the table (`CREATE TABLE ef_temp_...`, copy, drop, rename). Always verify `PRAGMA foreign_keys = OFF` handling around SQLite table rebuilds.
- **Oracle:** Identifiers and empty-string `"" == NULL` semantics differ from ANSI SQL! Test `NVARCHAR2` empty string bindings carefully since Oracle treats `''` as `NULL`.

---

## 7. Production Migration Delivery & Execution Plan Verification

### Idempotent Scripts & EF Core Migration Bundles (Never `Database.Migrate()` on Web Startup)
Generate deterministic deployment artifacts during CI builds so DBAs can inspect DDL and multi-replica pods start instantaneously with least-privilege runtime credentials:

```powershell
# Option A: Idempotent SQL script (safe to re-run across environments; checks __EFMigrationsHistory)
dotnet ef migrations script --idempotent --output ./artifacts/migrations-idempotent.sql

# Option B: Self-contained EF Core Migration Bundle executable for CI/CD release stages
dotnet ef migrations bundle --self-contained -r win-x64 --output ./artifacts/efbundle.exe
```

### Verifying Execution Plans in `./scratch/` Before Shipping
Never guess whether an index will be used—capture actual operator plans on realistic row distributions:
- **SQL Server:** Run `SET STATISTICS IO, TIME ON;` and inspect **Actual Execution Plan** XML for `Index Seek` vs `Index Scan`, `Key Lookup` logical reads, `CONVERT_IMPLICIT` warnings, and `tempdb` sort/hash spills.
- **PostgreSQL:** Run `EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT)` inside a rolled-back `BEGIN; ... ROLLBACK;` block in `./scratch/` to inspect `shared hit` vs `read` buffers and verify `Index Only Scan` / `Bitmap Heap Scan` selectivity.
