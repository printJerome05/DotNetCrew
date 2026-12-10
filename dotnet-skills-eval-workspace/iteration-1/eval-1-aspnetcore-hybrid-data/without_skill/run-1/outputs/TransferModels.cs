using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace InventoryApp.Features.Transfers;

public enum TransferStatus
{
    Completed = 1,
    Cancelled = 2
}

public sealed class Warehouse
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class Product
{
    public Guid Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class StockLevel
{
    public Guid Id { get; set; }
    public Guid WarehouseId { get; set; }
    public Guid ProductId { get; set; }
    public int QuantityOnHand { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];

    public Warehouse Warehouse { get; set; } = null!;
    public Product Product { get; set; } = null!;
}

public sealed class InventoryTransfer
{
    public Guid Id { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public Guid SourceWarehouseId { get; set; }
    public Guid DestinationWarehouseId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public string? Notes { get; set; }
    public TransferStatus Status { get; set; } = TransferStatus.Completed;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }

    public Warehouse SourceWarehouse { get; set; } = null!;
    public Warehouse DestinationWarehouse { get; set; } = null!;
    public Product Product { get; set; } = null!;
}

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<Warehouse> Warehouses => Set<Warehouse>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockLevel> StockLevels => Set<StockLevel>();
    public DbSet<InventoryTransfer> InventoryTransfers => Set<InventoryTransfer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Warehouse>(entity =>
        {
            entity.ToTable("Warehouses");
            entity.HasKey(w => w.Id);
            entity.Property(w => w.Code).HasMaxLength(32).IsRequired();
            entity.Property(w => w.Name).HasMaxLength(150).IsRequired();
            entity.HasIndex(w => w.Code).IsUnique();
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Sku).HasMaxLength(64).IsRequired();
            entity.Property(p => p.Name).HasMaxLength(200).IsRequired();
            entity.HasIndex(p => p.Sku).IsUnique();
        });

        modelBuilder.Entity<StockLevel>(entity =>
        {
            entity.ToTable("StockLevels", t =>
                t.HasCheckConstraint("CK_StockLevels_QuantityOnHand_NonNegative", "[QuantityOnHand] >= 0"));
            entity.HasKey(s => s.Id);
            entity.Property(s => s.RowVersion).IsRowVersion().IsConcurrencyToken();
            entity.HasIndex(s => new { s.WarehouseId, s.ProductId }).IsUnique();

            entity.HasOne(s => s.Warehouse)
                .WithMany()
                .HasForeignKey(s => s.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.Product)
                .WithMany()
                .HasForeignKey(s => s.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InventoryTransfer>(entity =>
        {
            entity.ToTable("InventoryTransfers", t =>
            {
                t.HasCheckConstraint("CK_InventoryTransfers_Quantity_Positive", "[Quantity] > 0");
                t.HasCheckConstraint("CK_InventoryTransfers_DistinctWarehouses", "[SourceWarehouseId] <> [DestinationWarehouseId]");
            });

            entity.HasKey(t => t.Id);
            entity.Property(t => t.ReferenceNumber).HasMaxLength(40).IsRequired();
            entity.Property(t => t.Notes).HasMaxLength(500);
            entity.Property(t => t.CreatedBy).HasMaxLength(150).IsRequired();
            entity.Property(t => t.Status).HasConversion<int>();
            entity.HasIndex(t => t.ReferenceNumber).IsUnique();
            entity.HasIndex(t => t.CreatedAtUtc);

            entity.HasOne(t => t.SourceWarehouse)
                .WithMany()
                .HasForeignKey(t => t.SourceWarehouseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.DestinationWarehouse)
                .WithMany()
                .HasForeignKey(t => t.DestinationWarehouseId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.Product)
                .WithMany()
                .HasForeignKey(t => t.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

public sealed record CreateTransferRequest : IValidatableObject
{
    [Required]
    public Guid SourceWarehouseId { get; init; }

    [Required]
    public Guid DestinationWarehouseId { get; init; }

    [Required]
    public Guid ProductId { get; init; }

    [Range(1, 1_000_000, ErrorMessage = "Quantity must be between 1 and 1,000,000.")]
    public int Quantity { get; init; }

    [StringLength(500, ErrorMessage = "Notes cannot exceed 500 characters.")]
    public string? Notes { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SourceWarehouseId == Guid.Empty)
        {
            yield return new ValidationResult(
                "A valid source warehouse is required.",
                [nameof(SourceWarehouseId)]);
        }

        if (DestinationWarehouseId == Guid.Empty)
        {
            yield return new ValidationResult(
                "A valid destination warehouse is required.",
                [nameof(DestinationWarehouseId)]);
        }

        if (ProductId == Guid.Empty)
        {
            yield return new ValidationResult(
                "A valid product is required.",
                [nameof(ProductId)]);
        }

        if (SourceWarehouseId != Guid.Empty && SourceWarehouseId == DestinationWarehouseId)
        {
            yield return new ValidationResult(
                "Destination warehouse must be different from the source warehouse.",
                [nameof(DestinationWarehouseId)]);
        }
    }
}

public sealed record TransferSummaryDto(
    Guid Id,
    string ReferenceNumber,
    Guid ProductId,
    string ProductSku,
    string ProductName,
    Guid SourceWarehouseId,
    string SourceWarehouseCode,
    string SourceWarehouseName,
    Guid DestinationWarehouseId,
    string DestinationWarehouseCode,
    string DestinationWarehouseName,
    int Quantity,
    int SourceRemainingQuantity,
    int DestinationNewQuantity,
    string? Notes,
    TransferStatus Status,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc);

public sealed record WarehouseOptionDto(Guid Id, string Code, string Name);

public sealed record ProductOptionDto(Guid Id, string Sku, string Name);

public sealed record TransferFormLookupsDto(
    IReadOnlyList<WarehouseOptionDto> Warehouses,
    IReadOnlyList<ProductOptionDto> Products);

public sealed class TransferCreateViewModel : IValidatableObject
{
    [Display(Name = "Source warehouse")]
    [Required(ErrorMessage = "Select a source warehouse.")]
    public Guid? SourceWarehouseId { get; set; }

    [Display(Name = "Destination warehouse")]
    [Required(ErrorMessage = "Select a destination warehouse.")]
    public Guid? DestinationWarehouseId { get; set; }

    [Display(Name = "Product")]
    [Required(ErrorMessage = "Select a product to transfer.")]
    public Guid? ProductId { get; set; }

    [Display(Name = "Quantity")]
    [Required(ErrorMessage = "Enter a transfer quantity.")]
    [Range(1, 1_000_000, ErrorMessage = "Quantity must be between 1 and 1,000,000.")]
    public int? Quantity { get; set; }

    [Display(Name = "Transfer notes")]
    [StringLength(500, ErrorMessage = "Notes must be 500 characters or fewer.")]
    public string? Notes { get; set; }

    public IReadOnlyList<WarehouseOptionDto> Warehouses { get; set; } = [];
    public IReadOnlyList<ProductOptionDto> Products { get; set; } = [];
    public IReadOnlyList<TransferSummaryDto> RecentTransfers { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (SourceWarehouseId.HasValue
            && DestinationWarehouseId.HasValue
            && SourceWarehouseId.Value == DestinationWarehouseId.Value)
        {
            yield return new ValidationResult(
                "Destination warehouse must be different from the source warehouse.",
                [nameof(DestinationWarehouseId)]);
        }
    }
}

public enum TransferErrorType
{
    Validation,
    NotFound,
    InsufficientStock,
    ConcurrencyConflict
}

public sealed record TransferError(
    TransferErrorType Type,
    string Code,
    string Title,
    string Detail,
    string? TargetField = null,
    IReadOnlyDictionary<string, object?>? Extensions = null)
{
    public static TransferError Validation(string detail, string? targetField = null) =>
        new(TransferErrorType.Validation, "validation_error", "Invalid transfer request", detail, targetField);

    public static TransferError NotFound(string detail, string? targetField = null) =>
        new(TransferErrorType.NotFound, "resource_not_found", "Referenced inventory resource not found", detail, targetField);

    public static TransferError InsufficientStock(
        Guid sourceWarehouseId,
        Guid productId,
        int availableQuantity,
        int requestedQuantity) =>
        new(
            TransferErrorType.InsufficientStock,
            "insufficient_stock",
            "Insufficient stock at source warehouse",
            $"Requested {requestedQuantity} unit(s), but only {availableQuantity} unit(s) are currently available.",
            nameof(CreateTransferRequest.Quantity),
            new Dictionary<string, object?>
            {
                ["sourceWarehouseId"] = sourceWarehouseId,
                ["productId"] = productId,
                ["availableQuantity"] = availableQuantity,
                ["requestedQuantity"] = requestedQuantity
            });

    public static TransferError ConcurrencyConflict() =>
        new(
            TransferErrorType.ConcurrencyConflict,
            "concurrency_conflict",
            "Inventory changed concurrently",
            "The stock level was modified by another transfer while this request was being processed. Refresh and try again.");
}

public sealed record TransferOperationResult
{
    public bool IsSuccess => Error is null && Transfer is not null;
    public TransferSummaryDto? Transfer { get; init; }
    public TransferError? Error { get; init; }

    public static TransferOperationResult Success(TransferSummaryDto transfer) =>
        new() { Transfer = transfer };

    public static TransferOperationResult Failure(TransferError error) =>
        new() { Error = error };
}
