using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage;

namespace InventoryApp.Features.Transfers;

public interface IInventoryTransferService
{
    Task<TransferReceiptDto> ExecuteTransferAsync(
        Guid tenantId,
        string userId,
        CreateTransferRequest request,
        CancellationToken ct);
}

/// <summary>
/// Executes atomic warehouse-to-warehouse inventory transfers using the Hybrid .NET Data Pattern:
/// EF Core handles transactional aggregate writes and optimistic concurrency, while Dapper
/// projects the post-write receipt inside the exact same DbConnection and DbTransaction.
/// </summary>
public sealed class InventoryTransferService(
    InventoryDbContext db,
    ITransferReadRepository readRepository,
    TimeProvider timeProvider,
    ILogger<InventoryTransferService> logger) : IInventoryTransferService
{
    public async Task<TransferReceiptDto> ExecuteTransferAsync(
        Guid tenantId,
        string userId,
        CreateTransferRequest request,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentNullException.ThrowIfNull(request);

        var normalizedSku = request.Sku.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(normalizedSku))
        {
            throw new DomainRuleViolationException("SKU cannot be empty.");
        }

        if (request.SourceWarehouseId == request.DestinationWarehouseId)
        {
            throw new DomainRuleViolationException("Source and destination warehouses must be distinct.");
        }

        if (request.Quantity <= 0m)
        {
            throw new DomainRuleViolationException("Transfer quantity must be greater than zero.");
        }

        // Open a single ACID transaction shared by EF Core writes and Dapper post-write projection.
        await using IDbContextTransaction efTransaction =
            await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        // Connection ownership rule: DbContext owns this DbConnection; never dispose it manually.
        DbConnection sharedConnection = db.Database.GetDbConnection();
        DbTransaction sharedTransaction = efTransaction.GetDbTransaction();

        // Check idempotency key inside the transaction to prevent duplicate transfers on retries.
        if (request.IdempotencyKey is Guid idempotencyKey && idempotencyKey != Guid.Empty)
        {
            var existingTransferId = await db.InventoryTransfers
                .AsNoTracking()
                .Where(t => t.TenantId == tenantId && t.IdempotencyKey == idempotencyKey)
                .Select(t => (Guid?)t.Id)
                .FirstOrDefaultAsync(ct);

            if (existingTransferId.HasValue)
            {
                var existingReceipt = await readRepository.GetTransferReceiptInTransactionAsync(
                    sharedConnection,
                    sharedTransaction,
                    tenantId,
                    existingTransferId.Value,
                    ct);

                await efTransaction.CommitAsync(ct);
                return existingReceipt ?? throw new TransferNotFoundException(
                    $"Existing idempotent transfer '{existingTransferId.Value}' could not be projected.");
            }
        }

        // Verify both warehouses belong to the authenticated tenant (prevents cross-tenant IDOR).
        var warehouseIds = new[] { request.SourceWarehouseId, request.DestinationWarehouseId };
        var activeWarehouseCount = await db.Warehouses
            .AsNoTracking()
            .CountAsync(w => w.TenantId == tenantId && w.IsActive && warehouseIds.Contains(w.Id), ct);

        if (activeWarehouseCount != 2)
        {
            throw new TransferNotFoundException(
                "One or both specified warehouses were not found or are inactive for this tenant.");
        }

        // Deterministic key ordering prevents SQL deadlocks when concurrent transfers move stock in opposite directions.
        var (firstWarehouseId, secondWarehouseId) =
            request.SourceWarehouseId.CompareTo(request.DestinationWarehouseId) < 0
                ? (request.SourceWarehouseId, request.DestinationWarehouseId)
                : (request.DestinationWarehouseId, request.SourceWarehouseId);

        // Acquire row-level update locks in deterministic warehouse order inside the shared transaction.
        await readRepository.LockStockBucketsInOrderAsync(
            sharedConnection,
            sharedTransaction,
            tenantId,
            normalizedSku,
            firstWarehouseId,
            secondWarehouseId,
            ct);

        // Load tracked EF Core stock aggregates for domain mutations & optimistic concurrency.
        var stockBuckets = await db.WarehouseStocks
            .Where(s => s.TenantId == tenantId &&
                        s.Sku == normalizedSku &&
                        (s.WarehouseId == firstWarehouseId || s.WarehouseId == secondWarehouseId))
            .OrderBy(s => s.WarehouseId)
            .ToListAsync(ct);

        var sourceStock = stockBuckets.FirstOrDefault(s => s.WarehouseId == request.SourceWarehouseId);
        if (sourceStock is null)
        {
            throw new InsufficientStockException(
                $"No stock record exists for SKU '{normalizedSku}' in the selected source warehouse.");
        }

        if (sourceStock.QuantityOnHand < request.Quantity)
        {
            throw new InsufficientStockException(
                $"Insufficient stock for SKU '{normalizedSku}'. Available: {sourceStock.QuantityOnHand:N4}, requested: {request.Quantity:N4}.");
        }

        DateTimeOffset utcNow = timeProvider.GetUtcNow();

        var destinationStock = stockBuckets.FirstOrDefault(s => s.WarehouseId == request.DestinationWarehouseId);
        if (destinationStock is null)
        {
            destinationStock = WarehouseStock.Create(
                tenantId,
                request.DestinationWarehouseId,
                normalizedSku,
                initialQuantity: 0m,
                utcNow);
            db.WarehouseStocks.Add(destinationStock);
        }

        sourceStock.Debit(request.Quantity, utcNow);
        destinationStock.Credit(request.Quantity, utcNow);

        var transfer = InventoryTransfer.Create(
            tenantId: tenantId,
            sku: normalizedSku,
            sourceWarehouseId: request.SourceWarehouseId,
            destinationWarehouseId: request.DestinationWarehouseId,
            quantity: request.Quantity,
            referenceNote: request.ReferenceNote,
            idempotencyKey: request.IdempotencyKey,
            createdByUserId: userId,
            utcNow: utcNow);

        db.InventoryTransfers.Add(transfer);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(
                ex,
                "Optimistic concurrency conflict transferring SKU {Sku} for tenant {TenantId}",
                normalizedSku,
                tenantId);
            throw new ConcurrencyConflictException(
                "Inventory balances changed concurrently while executing this transfer. Please review current balances and retry.",
                ex);
        }

        // Dapper read projection enlisted on the SAME DbConnection + DbTransaction sees the newly flushed writes atomically.
        var receipt = await readRepository.GetTransferReceiptInTransactionAsync(
            sharedConnection,
            sharedTransaction,
            tenantId,
            transfer.Id,
            ct) ?? throw new TransferNotFoundException(
                $"Committed transfer projection '{transfer.Id}' could not be loaded.");

        await efTransaction.CommitAsync(ct);

        logger.LogInformation(
            "Completed inventory transfer {TransferNumber} ({TransferId}) for tenant {TenantId}: {Quantity} x {Sku}",
            receipt.TransferNumber,
            receipt.TransferId,
            tenantId,
            receipt.Quantity,
            receipt.Sku);

        return receipt;
    }
}

// -----------------------------------------------------------------------------
// EF Core Persistence Model & DbContext Configuration
// -----------------------------------------------------------------------------

public interface ITenantProvider
{
    Guid CurrentTenantId { get; }
}

public sealed class InventoryDbContext(
    DbContextOptions<InventoryDbContext> options,
    ITenantProvider tenantProvider) : DbContext(options)
{
    // Instance property referenced by Global Query Filters (never capture a local variable in OnModelCreating).
    public Guid CurrentTenantId => tenantProvider.CurrentTenantId;

    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<WarehouseStock> WarehouseStocks => Set<WarehouseStock>();
    public DbSet<InventoryTransfer> InventoryTransfers => Set<InventoryTransfer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new WarehouseConfiguration(this));
        modelBuilder.ApplyConfiguration(new WarehouseStockConfiguration(this));
        modelBuilder.ApplyConfiguration(new InventoryTransferConfiguration(this));
    }
}

public sealed class Warehouse
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
}

public sealed class WarehouseStock
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid WarehouseId { get; private set; }
    public string Sku { get; private set; } = string.Empty;
    public decimal QuantityOnHand { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    private WarehouseStock() { }

    public static WarehouseStock Create(
        Guid tenantId,
        Guid warehouseId,
        string sku,
        decimal initialQuantity,
        DateTimeOffset utcNow) => new()
    {
        Id = Guid.CreateVersion7(),
        TenantId = tenantId,
        WarehouseId = warehouseId,
        Sku = sku,
        QuantityOnHand = initialQuantity,
        UpdatedAtUtc = utcNow
    };

    public void Debit(decimal quantity, DateTimeOffset utcNow)
    {
        if (quantity <= 0m)
        {
            throw new DomainRuleViolationException("Debit quantity must be positive.");
        }

        if (QuantityOnHand < quantity)
        {
            throw new InsufficientStockException(
                $"Insufficient stock for SKU '{Sku}'. Available: {QuantityOnHand:N4}, requested: {quantity:N4}.");
        }

        QuantityOnHand -= quantity;
        UpdatedAtUtc = utcNow;
    }

    public void Credit(decimal quantity, DateTimeOffset utcNow)
    {
        if (quantity <= 0m)
        {
            throw new DomainRuleViolationException("Credit quantity must be positive.");
        }

        QuantityOnHand += quantity;
        UpdatedAtUtc = utcNow;
    }
}

public sealed class InventoryTransfer
{
    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public string TransferNumber { get; private set; } = string.Empty;
    public string Sku { get; private set; } = string.Empty;
    public Guid SourceWarehouseId { get; private set; }
    public Guid DestinationWarehouseId { get; private set; }
    public decimal Quantity { get; private set; }
    public string? ReferenceNote { get; private set; }
    public Guid? IdempotencyKey { get; private set; }
    public string CreatedByUserId { get; private set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; private set; }

    private InventoryTransfer() { }

    public static InventoryTransfer Create(
        Guid tenantId,
        string sku,
        Guid sourceWarehouseId,
        Guid destinationWarehouseId,
        decimal quantity,
        string? referenceNote,
        Guid? idempotencyKey,
        string createdByUserId,
        DateTimeOffset utcNow)
    {
        var id = Guid.CreateVersion7();
        var suffix = id.ToString("N")[..8].ToUpperInvariant();
        return new InventoryTransfer
        {
            Id = id,
            TenantId = tenantId,
            TransferNumber = $"TRF-{utcNow:yyyyMMdd}-{suffix}",
            Sku = sku,
            SourceWarehouseId = sourceWarehouseId,
            DestinationWarehouseId = destinationWarehouseId,
            Quantity = quantity,
            ReferenceNote = string.IsNullOrWhiteSpace(referenceNote) ? null : referenceNote.Trim(),
            IdempotencyKey = idempotencyKey == Guid.Empty ? null : idempotencyKey,
            CreatedByUserId = createdByUserId,
            CreatedAtUtc = utcNow
        };
    }
}

internal sealed class WarehouseConfiguration(InventoryDbContext db) : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.ToTable("Warehouses", "dbo");
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Code).HasMaxLength(32).IsUnicode(false).IsRequired();
        builder.Property(w => w.Name).HasMaxLength(120).IsRequired();

        builder.HasQueryFilter(w => w.TenantId == db.CurrentTenantId);
        builder.HasIndex(w => new { w.TenantId, w.Code }).IsUnique();
    }
}

internal sealed class WarehouseStockConfiguration(InventoryDbContext db) : IEntityTypeConfiguration<WarehouseStock>
{
    public void Configure(EntityTypeBuilder<WarehouseStock> builder)
    {
        builder.ToTable("WarehouseStocks", "dbo");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Sku).HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.Property(s => s.QuantityOnHand).HasPrecision(18, 4).IsRequired();
        builder.Property(s => s.RowVersion).IsRowVersion();

        builder.HasQueryFilter(s => s.TenantId == db.CurrentTenantId);
        builder.HasIndex(s => new { s.TenantId, s.Sku, s.WarehouseId }).IsUnique();
    }
}

internal sealed class InventoryTransferConfiguration(InventoryDbContext db) : IEntityTypeConfiguration<InventoryTransfer>
{
    public void Configure(EntityTypeBuilder<InventoryTransfer> builder)
    {
        builder.ToTable("InventoryTransfers", "dbo");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.TransferNumber).HasMaxLength(32).IsUnicode(false).IsRequired();
        builder.Property(t => t.Sku).HasMaxLength(64).IsUnicode(false).IsRequired();
        builder.Property(t => t.Quantity).HasPrecision(18, 4).IsRequired();
        builder.Property(t => t.ReferenceNote).HasMaxLength(250);
        builder.Property(t => t.CreatedByUserId).HasMaxLength(128).IsRequired();

        builder.HasQueryFilter(t => t.TenantId == db.CurrentTenantId);
        builder.HasIndex(t => new { t.TenantId, t.CreatedAtUtc, t.Id }).IsDescending(false, true, true);
        builder.HasIndex(t => new { t.TenantId, t.IdempotencyKey })
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL");
    }
}

// -----------------------------------------------------------------------------
// Domain Exceptions (Translated to RFC 9457 ProblemDetails at HTTP Boundary)
// -----------------------------------------------------------------------------

public sealed class TransferNotFoundException(string message) : Exception(message);

public sealed class InsufficientStockException(string message) : Exception(message);

public sealed class DomainRuleViolationException(string message) : Exception(message);

public sealed class ConcurrencyConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);
