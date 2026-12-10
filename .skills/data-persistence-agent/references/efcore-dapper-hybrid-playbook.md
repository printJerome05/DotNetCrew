# EF Core + Dapper Hybrid Persistence Playbook (`.NET 8 / 9 / 10`)

## Table of Contents
1. [Sharing Connections & Transactions Between EF Core and Dapper](#1-sharing-connections--transactions-between-ef-core-and-dapper)
2. [`AsNoTracking`, `.Select()` Projections & Eliminating N+1 Queries](#2-asnotracking-select-projections--eliminating-n1-queries)
3. [`AsSplitQuery` vs. Single-Query Cartesian Explosion](#3-assplitquery-vs-single-query-cartesian-explosion)
4. [Set-Based `ExecuteUpdateAsync` & `ExecuteDeleteAsync` Gotchas](#4-set-based-executeupdateasync--executedeleteasync-gotchas)
5. [Global Query Filters for Multi-Tenancy & Soft Delete](#5-global-query-filters-for-multi-tenancy--soft-delete)
6. [`ValueConverter`s, JSON Columns & SARGability Traps](#6-valueconverters-json-columns--sargability-traps)
7. [Dapper `DbString`, `CommandDefinition` & Multi-Mapping](#7-dapper-dbstring-commanddefinition--multi-mapping)
8. [Compiled Queries & `IDbContextFactory` Lifetimes](#8-compiled-queries--idbcontextfactory-lifetimes)

---

## 1. Sharing Connections & Transactions Between EF Core and Dapper

In the **Hybrid `.NET` Data Pattern**, EF Core owns schema migrations and aggregate state mutations, while Dapper executes complex analytical reads, window functions, or bulk lookups—often inside the **exact same ACID transaction**!

### Enlisting Dapper in an Active `DbContext` Transaction

Always pass `DbContext.Database.GetDbTransaction()` into Dapper's `CommandDefinition` and propagate `CancellationToken`:

```csharp
using System.Data;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

public sealed class InvoiceSettlementService(AppDbContext db)
{
    public async Task<SettlementReceiptDto> SettleCustomerAccountAsync(
        Guid customerId,
        decimal paymentAmount,
        CancellationToken ct)
    {
        await using IDbContextTransaction efTx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        DbConnection conn = db.Database.GetDbConnection();
        DbTransaction underlyingTx = efTx.GetDbTransaction();

        // 1. Mutate domain aggregate via EF Core
        var payment = Payment.Create(customerId, paymentAmount, DateTimeOffset.UtcNow);
        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);

        // 2. Run a window-function aging summary via Dapper inside the SAME transaction!
        const string agingSql = """
            SELECT
                COUNT(1) AS OpenInvoiceCount,
                COALESCE(SUM(BalanceRemaining), 0.0000) AS RemainingExposure
            FROM dbo.Invoices
            WHERE CustomerId = @CustomerId
              AND IsDeleted = 0
              AND Status <> 3;
            """;

        var cmd = new CommandDefinition(
            commandText: agingSql,
            parameters: new { CustomerId = customerId },
            transaction: underlyingTx,
            cancellationToken: ct);

        var summary = await conn.QuerySingleAsync<AccountAgingRow>(cmd);

        await efTx.CommitAsync(ct);
        return new SettlementReceiptDto(payment.Id, summary.OpenInvoiceCount, summary.RemainingExposure);
    }
}
```

> **Connection Ownership Rule:** Never manually call `conn.Dispose()` on the `DbConnection` returned by `db.Database.GetDbConnection()`—`AppDbContext` owns that connection's lifetime and disposes it when the scope ends!

---

## 2. `AsNoTracking`, `.Select()` Projections & Eliminating N+1 Queries

- **Project Before Materializing:** Calling `await db.Orders.Include(o => o.Customer).Include(o => o.Lines).ToListAsync(ct)` just to display a 5-column summary grid pulls every `NVARCHAR(MAX)` column across three tables and snapshots every entity in the change tracker.
- **When `.Select(...)` Returns a Pure DTO:** EF Core **automatically skips entity change tracking** when the final projection contains zero entity types! Add `.AsNoTracking()` explicitly when materializing read-only entity graphs or to make read-only intent unmistakable.
- **Prevent N+1 Loops:** Never execute `await db.SubItems.Where(...)` inside a `foreach` loop over parent rows. Either project child summaries inside `.Select(...)`, batch-fetch via `WHERE ParentId IN @Ids` (`Contains`), or use `ILookup<Guid, ChildDto>`.

```csharp
// Optimal single-SQL read projection with server-side pagination
public async Task<PagedResult<OrderListItemDto>> GetOrdersPageAsync(
    Guid tenantId, int page, int pageSize, CancellationToken ct)
{
    int clampedSize = Math.Clamp(pageSize, 1, 100);
    var baseQuery = db.Orders
        .AsNoTracking()
        .Where(o => o.TenantId == tenantId && o.PlacedAtUtc >= _windowStart);

    int totalCount = await baseQuery.CountAsync(ct);

    List<OrderListItemDto> items = await baseQuery
        .OrderByDescending(o => o.PlacedAtUtc)
        .ThenByDescending(o => o.Id) // Deterministic tie-breaker prevents duplicate/skipped rows across pages!
        .Skip((page - 1) * clampedSize)
        .Take(clampedSize)
        .Select(o => new OrderListItemDto(
            o.Id,
            o.OrderNumber,
            o.Customer.DisplayName,
            o.TotalAmount,
            o.Lines.Count))
        .ToListAsync(ct);

    return new PagedResult<OrderListItemDto>(items, totalCount, page, clampedSize);
}
```

---

## 3. `AsSplitQuery` vs. Single-Query Cartesian Explosion

When loading an aggregate root with **multiple** one-to-many collection navigations for a write command:
- `db.Orders.Include(o => o.Lines).Include(o => o.AuditEvents).Include(o => o.Shipments)` in single-query mode produces `Lines × AuditEvents × Shipments` cross-multiplied rows (`100 × 50 × 10 = 50,000` duplicated network rows for a **single** order!).
- Apply `.AsSplitQuery()` on multi-collection `.Include()` chains so EF Core issues `1 + N` focused queries (`4` clean queries instead of a 50,000-row Cartesian product).
- **Consistency Note:** Split queries run as separate `SELECT` statements; wrap `.AsSplitQuery()` inside a `RepeatableRead` or `Snapshot` transaction if concurrent writes between the split `SELECT`s must be prevented.

---

## 4. Set-Based `ExecuteUpdateAsync` & `ExecuteDeleteAsync` Gotchas

Introduced in EF Core 7+, `ExecuteUpdateAsync` and `ExecuteDeleteAsync` translate directly into SQL `UPDATE` / `DELETE` statements without loading entities into memory:

```csharp
int archivedCount = await db.Notifications
    .Where(n => n.TenantId == tenantId && !n.IsRead && n.CreatedAtUtc < cutoffUtc)
    .ExecuteUpdateAsync(setters => setters
        .SetProperty(n => n.IsArchived, true)
        .SetProperty(n => n.ArchivedAtUtc, DateTimeOffset.UtcNow), ct);
```

**Three Critical Caveats:**
1. **Bypasses the Change Tracker:** Entities already tracked in the current `DbContext` instance are **NOT** updated in memory! Either run `ExecuteUpdateAsync` on a fresh `DbContext` before loading entities, or call `db.ChangeTracker.Clear()` afterward.
2. **Bypasses `SaveChanges` Interceptors & Domain Events:** Audit-trail interceptors (`SaveChangesInterceptor`) do **not** run on `ExecuteUpdateAsync`—explicitly include `UpdatedAtUtc` / `UpdatedBy` inside `.SetProperty(...)`.
3. **Executes Immediately:** Unlike `db.Remove()`, `ExecuteDeleteAsync` hits the database immediately without waiting for `SaveChangesAsync()`—enclose inside an explicit `BeginTransactionAsync` if coordinating multiple mutations.

---

## 5. Global Query Filters for Multi-Tenancy & Soft Delete

```csharp
modelBuilder.Entity<Invoice>(b =>
{
    // Reference a DbContext instance property (e.g., this.CurrentTenantId), NEVER a captured local variable!
    b.HasQueryFilter(i => i.TenantId == CurrentTenantId && !i.IsDeleted);

    // Ensure composite indexes lead with TenantId and cover IsDeleted!
    b.HasIndex(i => new { i.TenantId, i.Status, i.DueDate })
     .HasFilter("[IsDeleted] = 0");
});
```

- **Why `this.CurrentTenantId` Matters:** Capturing a local variable inside `OnModelCreating` freezes the very first tenant's ID into the compiled EF model cache forever—leaking data across tenants! Always reference a property on the `DbContext` instance itself.
- **Named Query Filters (`.NET 10`):** In EF Core 10, register named filters (`HasQueryFilter("SoftDelete", ...)` and `HasQueryFilter("Tenant", ...)`) so admin trash-recovery screens can selectively disable `IgnoreQueryFilters(["SoftDelete"])` **without** disabling tenant isolation!

---

## 6. `ValueConverter`s, JSON Columns & SARGability Traps

- Converting strongly-typed IDs (`OrderId` readonly record struct wrapping `Guid`) via `ValueConverter<OrderId, Guid>` translates cleanly to `WHERE Id = @p0`.
- Avoid `ValueConverter`s that serialize structured fields to strings and then filter via `.Where(x => x.CustomCode.Value.StartsWith("US"))` unless verified via `.ToQueryString()`—some string/custom converters force client issues or `CAST(...)` wrappers that defeat index seeks!
- Use EF Core 8/9/10 `OwnsOne(..., b => b.ToJson())` (or native PostgreSQL `jsonb`) for flexible metadata documents, and promote frequently queried filter attributes to real indexed relational columns or computed persisted columns.

---

## 7. Dapper `DbString`, `CommandDefinition` & Multi-Mapping

By default, Dapper sends every C# `string` parameter as `NVARCHAR(4000)`. If a legacy SQL Server table indexes a `VARCHAR(30)` column (`CustomerCode VARCHAR(30)`), SQL Server has higher data-type precedence for `NVARCHAR` than `VARCHAR`—forcing an **implicit `CONVERT_IMPLICIT(NVARCHAR(30), [CustomerCode])` full index scan** across millions of rows!

```csharp
var parameters = new
{
    CustomerCode = new DbString
    {
        Value = customerCode,
        IsAnsi = true,     // Maps to VARCHAR instead of NVARCHAR -> preserves Index Seek!
        IsFixedLength = false,
        Length = 30        // Fixed parameter size -> zero plan-cache bloat!
    }
};
```

---

## 8. Compiled Queries & `IDbContextFactory` Lifetimes

- **Hot-Path Lookups:** For ultra-high-throughput endpoints (>1,000 RPS) running identical single-key or auth lookups, eliminate LINQ expression-tree hashing overhead with `EF.CompileAsyncQuery((AppDbContext db, Guid id, CancellationToken ct) => db.ApiKeys.AsNoTracking().FirstOrDefault(k => k.Id == id))`.
- **Blazor Interactive Server, WPF/WinForms & Background Workers:** Never hold a single scoped `DbContext` open across user idle time or concurrent `Task.WhenAll` calls (`DbContext` is **never** thread-safe!). Register `AddDbContextFactory<AppDbContext>()` and create short-lived `await using var db = await _factory.CreateDbContextAsync(ct);` per unit of work.
