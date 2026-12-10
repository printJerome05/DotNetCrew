# `data-persistence-agent/scratch/` — SQL Tuning, ER Modeling & Migration Dry-Run Lab

This folder is the isolated persistence workbench for **Pod 06 (`data-persistence-agent`)**. Never clutter application folders or `Migrations/` with experimental SQL scripts, half-baked index tests, or temporary ER diagrams—stage them here first.

---

## What Belongs in `./scratch/`

1. **ER Diagrams & Schema Drafts (`<feature>-erd.md`):**
   Mermaid `erDiagram` models verifying primary keys, foreign-key cardinality, tenant isolation columns, concurrency tokens (`RowVersion` / `xmin`), and `DECIMAL` precision before editing `DbContext` entities.
2. **Query & Execution Plan Labs (`<query>-plan-analysis.sql`):**
   - Side-by-side rewrites turning non-SARGable predicates or Cartesian `.Include()` queries into SARGable Dapper / EF Core `.Select()` projections.
   - Captured `SET STATISTICS IO, TIME ON` logical-read comparisons or `EXPLAIN (ANALYZE, BUFFERS)` notes.
3. **Migration Up / Down Dry-Runs (`<migration>-dryrun.sql`):**
   - Generated SQL output from `dotnet ef migrations script --idempotent` reviewed line-by-line against [`../assets/migration-safety-checklist.md`](../assets/migration-safety-checklist.md) to ensure zero unexpected table rebuilds or column drops (`DROP COLUMN` when an intended change was a rename/alter).

---

## Standard Dry-Run Workflow

1. Draft the schema or query experiment inside `./scratch/`.
2. Validate generated `.sql` and repository `.cs`/`.vb` files with the deterministic scanner:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File "..\scripts\Scan-DataLayerRisks.ps1" -Path "."
   ```
3. Once verified against LocalDB, SQLite, or `Testcontainers`, promote the clean migration or repository code into the target project and prune obsolete temporary files from `./scratch/`.
