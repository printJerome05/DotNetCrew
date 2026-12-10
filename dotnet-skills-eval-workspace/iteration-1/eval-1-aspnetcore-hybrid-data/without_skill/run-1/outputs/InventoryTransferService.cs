using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InventoryApp.Features.Transfers;

public interface IInventoryTransferService
{
    Task<TransferOperationResult> CreateTransferAsync(
        CreateTransferRequest request,
        string initiatedBy,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Orchestrates transactional inventory stock movements with EF Core writes and
/// reads back the projected summary via Dapper within the same database connection
/// and transaction before committing.
/// </summary>
public sealed class InventoryTransferService(
    InventoryDbContext dbContext,
    ITransferReadRepository readRepository,
    TimeProvider timeProvider,
    ILogger<InventoryTransferService> logger) : IInventoryTransferService
{
    public async Task<TransferOperationResult> CreateTransferAsync(
        CreateTransferRequest request,
        string initiatedBy,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var validationError = ValidateBusinessRules(request);
        if (validationError is not null)
        {
            return TransferOperationResult.Failure(validationError);
        }

        var actor = string.IsNullOrWhiteSpace(initiatedBy) ? "system" : initiatedBy.Trim();
        var executionStrategy = dbContext.Database.CreateExecutionStrategy();

        return await executionStrategy.ExecuteAsync(async ct =>
        {
            dbContext.ChangeTracker.Clear();

            await using var transaction = await dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                ct);

            var warehouseIds = new[] { request.SourceWarehouseId, request.DestinationWarehouseId };
            var activeWarehouses = await dbContext.Warehouses
                .AsNoTracking()
                .Where(w => warehouseIds.Contains(w.Id) && w.IsActive)
                .Select(w => w.Id)
                .ToListAsync(ct);

            if (!activeWarehouses.Contains(request.SourceWarehouseId))
            {
                return TransferOperationResult.Failure(
                    TransferError.NotFound(
                        $"Active source warehouse '{request.SourceWarehouseId}' was not found.",
                        nameof(CreateTransferRequest.SourceWarehouseId)));
            }

            if (!activeWarehouses.Contains(request.DestinationWarehouseId))
            {
                return TransferOperationResult.Failure(
                    TransferError.NotFound(
                        $"Active destination warehouse '{request.DestinationWarehouseId}' was not found.",
                        nameof(CreateTransferRequest.DestinationWarehouseId)));
            }

            var productExists = await dbContext.Products
                .AsNoTracking()
                .AnyAsync(p => p.Id == request.ProductId && p.IsActive, ct);

            if (!productExists)
            {
                return TransferOperationResult.Failure(
                    TransferError.NotFound(
                        $"Active product '{request.ProductId}' was not found.",
                        nameof(CreateTransferRequest.ProductId)));
            }

            var stockLevels = await dbContext.StockLevels
                .Where(s => s.ProductId == request.ProductId
                    && (s.WarehouseId == request.SourceWarehouseId
                        || s.WarehouseId == request.DestinationWarehouseId))
                .ToListAsync(ct);

            var sourceStock = stockLevels.SingleOrDefault(s => s.WarehouseId == request.SourceWarehouseId);
            var availableQuantity = sourceStock?.QuantityOnHand ?? 0;

            if (sourceStock is null || availableQuantity < request.Quantity)
            {
                return TransferOperationResult.Failure(
                    TransferError.InsufficientStock(
                        request.SourceWarehouseId,
                        request.ProductId,
                        availableQuantity,
                        request.Quantity));
            }

            var utcNow = timeProvider.GetUtcNow();

            sourceStock.QuantityOnHand -= request.Quantity;
            sourceStock.UpdatedAtUtc = utcNow;

            var destinationStock = stockLevels.SingleOrDefault(s => s.WarehouseId == request.DestinationWarehouseId);
            if (destinationStock is null)
            {
                destinationStock = new StockLevel
                {
                    Id = Guid.CreateVersion7(),
                    WarehouseId = request.DestinationWarehouseId,
                    ProductId = request.ProductId,
                    QuantityOnHand = request.Quantity,
                    UpdatedAtUtc = utcNow
                };
                dbContext.StockLevels.Add(destinationStock);
            }
            else
            {
                destinationStock.QuantityOnHand += request.Quantity;
                destinationStock.UpdatedAtUtc = utcNow;
            }

            var transfer = new InventoryTransfer
            {
                Id = Guid.CreateVersion7(),
                ReferenceNumber = GenerateReferenceNumber(utcNow),
                SourceWarehouseId = request.SourceWarehouseId,
                DestinationWarehouseId = request.DestinationWarehouseId,
                ProductId = request.ProductId,
                Quantity = request.Quantity,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                Status = TransferStatus.Completed,
                CreatedBy = actor,
                CreatedAtUtc = utcNow
            };

            dbContext.InventoryTransfers.Add(transfer);

            try
            {
                await dbContext.SaveChangesAsync(ct);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                logger.LogWarning(
                    ex,
                    "Concurrency conflict while transferring {Quantity} of product {ProductId} from {SourceWarehouseId} to {DestinationWarehouseId}.",
                    request.Quantity,
                    request.ProductId,
                    request.SourceWarehouseId,
                    request.DestinationWarehouseId);

                await transaction.RollbackAsync(ct);
                return TransferOperationResult.Failure(TransferError.ConcurrencyConflict());
            }

            // Read the rich joined projection via Dapper using the exact same DbConnection & DbTransaction
            // prior to committing so read-your-own-writes consistency is guaranteed.
            var summary = await readRepository.GetTransferSummaryByIdAsync(transfer.Id, ct);
            if (summary is null)
            {
                await transaction.RollbackAsync(ct);
                throw new InvalidOperationException(
                    $"Committed inventory transfer '{transfer.Id}' could not be projected within the active transaction.");
            }

            await transaction.CommitAsync(ct);

            logger.LogInformation(
                "Completed inventory transfer {ReferenceNumber} ({TransferId}): {Quantity} units of {ProductSku} from {SourceWarehouseCode} to {DestinationWarehouseCode} by {Actor}.",
                summary.ReferenceNumber,
                summary.Id,
                summary.Quantity,
                summary.ProductSku,
                summary.SourceWarehouseCode,
                summary.DestinationWarehouseCode,
                actor);

            return TransferOperationResult.Success(summary);
        }, cancellationToken);
    }

    private static TransferError? ValidateBusinessRules(CreateTransferRequest request)
    {
        if (request.SourceWarehouseId == Guid.Empty)
        {
            return TransferError.Validation(
                "A valid source warehouse must be specified.",
                nameof(CreateTransferRequest.SourceWarehouseId));
        }

        if (request.DestinationWarehouseId == Guid.Empty)
        {
            return TransferError.Validation(
                "A valid destination warehouse must be specified.",
                nameof(CreateTransferRequest.DestinationWarehouseId));
        }

        if (request.ProductId == Guid.Empty)
        {
            return TransferError.Validation(
                "A valid product must be specified.",
                nameof(CreateTransferRequest.ProductId));
        }

        if (request.SourceWarehouseId == request.DestinationWarehouseId)
        {
            return TransferError.Validation(
                "Source and destination warehouses must be different.",
                nameof(CreateTransferRequest.DestinationWarehouseId));
        }

        if (request.Quantity <= 0 || request.Quantity > 1_000_000)
        {
            return TransferError.Validation(
                "Transfer quantity must be between 1 and 1,000,000.",
                nameof(CreateTransferRequest.Quantity));
        }

        return null;
    }

    private static string GenerateReferenceNumber(DateTimeOffset utcNow)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        return $"TRF-{utcNow:yyyyMMdd}-{suffix}";
    }
}
