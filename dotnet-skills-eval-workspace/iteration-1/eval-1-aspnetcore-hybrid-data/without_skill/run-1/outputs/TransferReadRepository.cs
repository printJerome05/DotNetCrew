using System.Data;
using System.Data.Common;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace InventoryApp.Features.Transfers;

public interface ITransferReadRepository
{
    Task<TransferSummaryDto?> GetTransferSummaryByIdAsync(
        Guid transferId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TransferSummaryDto>> GetRecentTransfersAsync(
        int take = 20,
        Guid? warehouseId = null,
        CancellationToken cancellationToken = default);

    Task<TransferFormLookupsDto> GetFormLookupsAsync(
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Read-only Dapper projection repository that shares the active EF Core
/// <see cref="DbConnection"/> and <see cref="DbTransaction"/> (when present)
/// so write-then-read flows execute on a single connection/transaction boundary.
/// </summary>
public sealed class TransferReadRepository(InventoryDbContext dbContext) : ITransferReadRepository
{
    private const string TransferProjectionSelectSql = """
        SELECT
            t.Id,
            t.ReferenceNumber,
            t.ProductId,
            p.Sku AS ProductSku,
            p.Name AS ProductName,
            t.SourceWarehouseId,
            sw.Code AS SourceWarehouseCode,
            sw.Name AS SourceWarehouseName,
            t.DestinationWarehouseId,
            dw.Code AS DestinationWarehouseCode,
            dw.Name AS DestinationWarehouseName,
            t.Quantity,
            COALESCE(ss.QuantityOnHand, 0) AS SourceRemainingQuantity,
            COALESCE(ds.QuantityOnHand, 0) AS DestinationNewQuantity,
            t.Notes,
            t.Status,
            t.CreatedBy,
            t.CreatedAtUtc
        FROM dbo.InventoryTransfers AS t
        INNER JOIN dbo.Products AS p
            ON p.Id = t.ProductId
        INNER JOIN dbo.Warehouses AS sw
            ON sw.Id = t.SourceWarehouseId
        INNER JOIN dbo.Warehouses AS dw
            ON dw.Id = t.DestinationWarehouseId
        LEFT JOIN dbo.StockLevels AS ss
            ON ss.WarehouseId = t.SourceWarehouseId
            AND ss.ProductId = t.ProductId
        LEFT JOIN dbo.StockLevels AS ds
            ON ds.WarehouseId = t.DestinationWarehouseId
            AND ds.ProductId = t.ProductId
        """;

    public async Task<TransferSummaryDto?> GetTransferSummaryByIdAsync(
        Guid transferId,
        CancellationToken cancellationToken = default)
    {
        var (connection, transaction) = await GetSharedConnectionAsync(cancellationToken);

        const string sql = $"""
            {TransferProjectionSelectSql}
            WHERE t.Id = @TransferId;
            """;

        var command = new CommandDefinition(
            commandText: sql,
            parameters: new { TransferId = transferId },
            transaction: transaction,
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<TransferSummaryDto>(command);
    }

    public async Task<IReadOnlyList<TransferSummaryDto>> GetRecentTransfersAsync(
        int take = 20,
        Guid? warehouseId = null,
        CancellationToken cancellationToken = default)
    {
        var boundedTake = Math.Clamp(take, 1, 100);
        var (connection, transaction) = await GetSharedConnectionAsync(cancellationToken);

        const string sql = $"""
            {TransferProjectionSelectSql}
            WHERE (@WarehouseId IS NULL
                OR t.SourceWarehouseId = @WarehouseId
                OR t.DestinationWarehouseId = @WarehouseId)
            ORDER BY t.CreatedAtUtc DESC
            OFFSET 0 ROWS FETCH NEXT @Take ROWS ONLY;
            """;

        var command = new CommandDefinition(
            commandText: sql,
            parameters: new { Take = boundedTake, WarehouseId = warehouseId },
            transaction: transaction,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<TransferSummaryDto>(command);
        return rows.AsList();
    }

    public async Task<TransferFormLookupsDto> GetFormLookupsAsync(
        CancellationToken cancellationToken = default)
    {
        var (connection, transaction) = await GetSharedConnectionAsync(cancellationToken);

        const string sql = """
            SELECT Id, Code, Name
            FROM dbo.Warehouses
            WHERE IsActive = 1
            ORDER BY Name ASC;

            SELECT Id, Sku, Name
            FROM dbo.Products
            WHERE IsActive = 1
            ORDER BY Name ASC;
            """;

        var command = new CommandDefinition(
            commandText: sql,
            transaction: transaction,
            cancellationToken: cancellationToken);

        await using var multi = await connection.QueryMultipleAsync(command);
        var warehouses = (await multi.ReadAsync<WarehouseOptionDto>()).AsList();
        var products = (await multi.ReadAsync<ProductOptionDto>()).AsList();

        return new TransferFormLookupsDto(warehouses, products);
    }

    private async Task<(DbConnection Connection, DbTransaction? Transaction)> GetSharedConnectionAsync(
        CancellationToken cancellationToken)
    {
        var connection = dbContext.Database.GetDbConnection();
        var transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();

        if (connection.State != ConnectionState.Open)
        {
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
        }

        return (connection, transaction);
    }
}
