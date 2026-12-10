using System.Data;
using System.Data.Common;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace InventoryApp.Features.Transfers;

public sealed class InventoryDatabaseOptions
{
    public const string SectionName = "ConnectionStrings";

    public string InventoryDb { get; init; } = string.Empty;
}

public interface ITransferReadRepository
{
    /// <summary>
    /// Acquires deterministic UPDLOCK/HOLDLOCK locks on warehouse stock rows inside an active EF Core transaction.
    /// </summary>
    Task LockStockBucketsInOrderAsync(
        DbConnection sharedConnection,
        DbTransaction sharedTransaction,
        Guid tenantId,
        string sku,
        Guid firstWarehouseId,
        Guid secondWarehouseId,
        CancellationToken ct);

    /// <summary>
    /// Projects a complete transfer receipt + updated balances using the active EF Core DbConnection and DbTransaction.
    /// </summary>
    Task<TransferReceiptDto?> GetTransferReceiptInTransactionAsync(
        DbConnection sharedConnection,
        DbTransaction sharedTransaction,
        Guid tenantId,
        Guid transferId,
        CancellationToken ct);

    /// <summary>
    /// Reads a single transfer detail projection scoped to the caller's tenant.
    /// </summary>
    Task<TransferDetailDto?> GetTransferDetailAsync(
        Guid tenantId,
        Guid transferId,
        CancellationToken ct);

    /// <summary>
    /// Executes a server-side paginated Dapper projection with deterministic ordering and optional SARGable filters.
    /// </summary>
    Task<PagedResult<TransferSummaryDto>> GetPagedTransfersAsync(
        Guid tenantId,
        string? skuFilter,
        Guid? warehouseId,
        int page,
        int pageSize,
        CancellationToken ct);

    /// <summary>
    /// Lists active warehouses for dropdown selection scoped to the caller's tenant.
    /// </summary>
    Task<IReadOnlyList<WarehouseOptionDto>> GetActiveWarehousesAsync(
        Guid tenantId,
        CancellationToken ct);
}

/// <summary>
/// High-throughput Dapper read repository supporting both standalone read queries and
/// shared-connection/shared-transaction projections enlisted inside EF Core units of work.
/// </summary>
public sealed class TransferReadRepository(
    IOptions<InventoryDatabaseOptions> dbOptions) : ITransferReadRepository
{
    private readonly string _connectionString = dbOptions.Value.InventoryDb;

    public async Task LockStockBucketsInOrderAsync(
        DbConnection sharedConnection,
        DbTransaction sharedTransaction,
        Guid tenantId,
        string sku,
        Guid firstWarehouseId,
        Guid secondWarehouseId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sharedConnection);
        ArgumentNullException.ThrowIfNull(sharedTransaction);

        const string lockSql = """
            SELECT ws.Id
            FROM dbo.WarehouseStocks AS ws WITH (UPDLOCK, HOLDLOCK)
            WHERE ws.TenantId = @TenantId
              AND ws.Sku = @Sku
              AND ws.WarehouseId IN (@FirstWarehouseId, @SecondWarehouseId)
            ORDER BY ws.WarehouseId ASC;
            """;

        var parameters = new
        {
            TenantId = tenantId,
            Sku = CreateAnsiSkuParam(sku),
            FirstWarehouseId = firstWarehouseId,
            SecondWarehouseId = secondWarehouseId
        };

        var cmd = new CommandDefinition(
            commandText: lockSql,
            parameters: parameters,
            transaction: sharedTransaction,
            cancellationToken: ct);

        _ = await sharedConnection.QueryAsync<Guid>(cmd);
    }

    public async Task<TransferReceiptDto?> GetTransferReceiptInTransactionAsync(
        DbConnection sharedConnection,
        DbTransaction sharedTransaction,
        Guid tenantId,
        Guid transferId,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sharedConnection);
        ArgumentNullException.ThrowIfNull(sharedTransaction);

        const string receiptSql = """
            SELECT
                t.Id AS TransferId,
                t.TransferNumber,
                t.Sku,
                t.SourceWarehouseId,
                sw.Name AS SourceWarehouseName,
                COALESCE(ss.QuantityOnHand, CAST(0.0000 AS DECIMAL(18, 4))) AS SourceRemainingOnHand,
                t.DestinationWarehouseId,
                dw.Name AS DestinationWarehouseName,
                COALESCE(ds.QuantityOnHand, CAST(0.0000 AS DECIMAL(18, 4))) AS DestinationUpdatedOnHand,
                t.Quantity,
                t.ReferenceNote,
                t.CreatedByUserId,
                t.CreatedAtUtc
            FROM dbo.InventoryTransfers AS t
            INNER JOIN dbo.Warehouses AS sw
                ON sw.Id = t.SourceWarehouseId AND sw.TenantId = t.TenantId
            INNER JOIN dbo.Warehouses AS dw
                ON dw.Id = t.DestinationWarehouseId AND dw.TenantId = t.TenantId
            LEFT JOIN dbo.WarehouseStocks AS ss
                ON ss.TenantId = t.TenantId AND ss.WarehouseId = t.SourceWarehouseId AND ss.Sku = t.Sku
            LEFT JOIN dbo.WarehouseStocks AS ds
                ON ds.TenantId = t.TenantId AND ds.WarehouseId = t.DestinationWarehouseId AND ds.Sku = t.Sku
            WHERE t.TenantId = @TenantId
              AND t.Id = @TransferId;
            """;

        var cmd = new CommandDefinition(
            commandText: receiptSql,
            parameters: new { TenantId = tenantId, TransferId = transferId },
            transaction: sharedTransaction,
            cancellationToken: ct);

        return await sharedConnection.QuerySingleOrDefaultAsync<TransferReceiptDto>(cmd);
    }

    public async Task<TransferDetailDto?> GetTransferDetailAsync(
        Guid tenantId,
        Guid transferId,
        CancellationToken ct)
    {
        const string detailSql = """
            SELECT
                t.Id AS TransferId,
                t.TransferNumber,
                t.Sku,
                t.SourceWarehouseId,
                sw.Code AS SourceWarehouseCode,
                sw.Name AS SourceWarehouseName,
                t.DestinationWarehouseId,
                dw.Code AS DestinationWarehouseCode,
                dw.Name AS DestinationWarehouseName,
                t.Quantity,
                t.ReferenceNote,
                t.CreatedByUserId,
                t.CreatedAtUtc
            FROM dbo.InventoryTransfers AS t
            INNER JOIN dbo.Warehouses AS sw
                ON sw.Id = t.SourceWarehouseId AND sw.TenantId = t.TenantId
            INNER JOIN dbo.Warehouses AS dw
                ON dw.Id = t.DestinationWarehouseId AND dw.TenantId = t.TenantId
            WHERE t.TenantId = @TenantId
              AND t.Id = @TransferId;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);

        var cmd = new CommandDefinition(
            commandText: detailSql,
            parameters: new { TenantId = tenantId, TransferId = transferId },
            cancellationToken: ct);

        return await connection.QuerySingleOrDefaultAsync<TransferDetailDto>(cmd);
    }

    public async Task<PagedResult<TransferSummaryDto>> GetPagedTransfersAsync(
        Guid tenantId,
        string? skuFilter,
        Guid? warehouseId,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        int safePage = Math.Max(page, 1);
        int clampedPageSize = Math.Clamp(pageSize, 1, 100);
        int offset = (safePage - 1) * clampedPageSize;
        string? normalizedSku = string.IsNullOrWhiteSpace(skuFilter) ? null : skuFilter.Trim().ToUpperInvariant();

        const string pagedSql = """
            SELECT COUNT(1)
            FROM dbo.InventoryTransfers AS t
            WHERE t.TenantId = @TenantId
              AND (@Sku IS NULL OR t.Sku = @Sku)
              AND (@WarehouseId IS NULL OR t.SourceWarehouseId = @WarehouseId OR t.DestinationWarehouseId = @WarehouseId);

            SELECT
                t.Id AS TransferId,
                t.TransferNumber,
                t.Sku,
                sw.Code AS SourceWarehouseCode,
                dw.Code AS DestinationWarehouseCode,
                t.Quantity,
                t.CreatedAtUtc
            FROM dbo.InventoryTransfers AS t
            INNER JOIN dbo.Warehouses AS sw
                ON sw.Id = t.SourceWarehouseId AND sw.TenantId = t.TenantId
            INNER JOIN dbo.Warehouses AS dw
                ON dw.Id = t.DestinationWarehouseId AND dw.TenantId = t.TenantId
            WHERE t.TenantId = @TenantId
              AND (@Sku IS NULL OR t.Sku = @Sku)
              AND (@WarehouseId IS NULL OR t.SourceWarehouseId = @WarehouseId OR t.DestinationWarehouseId = @WarehouseId)
            ORDER BY t.CreatedAtUtc DESC, t.Id DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            TenantId = tenantId,
            Sku = normalizedSku is null ? null : CreateAnsiSkuParam(normalizedSku),
            WarehouseId = warehouseId,
            Offset = offset,
            PageSize = clampedPageSize
        };

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);

        var cmd = new CommandDefinition(
            commandText: pagedSql,
            parameters: parameters,
            cancellationToken: ct);

        await using var grid = await connection.QueryMultipleAsync(cmd);
        int totalCount = await grid.ReadSingleAsync<int>();
        var items = (await grid.ReadAsync<TransferSummaryDto>()).AsList();

        return new PagedResult<TransferSummaryDto>(items, totalCount, safePage, clampedPageSize);
    }

    public async Task<IReadOnlyList<WarehouseOptionDto>> GetActiveWarehousesAsync(
        Guid tenantId,
        CancellationToken ct)
    {
        const string warehousesSql = """
            SELECT
                w.Id AS WarehouseId,
                w.Code,
                w.Name
            FROM dbo.Warehouses AS w
            WHERE w.TenantId = @TenantId
              AND w.IsActive = 1
            ORDER BY w.Code ASC, w.Name ASC;
            """;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);

        var cmd = new CommandDefinition(
            commandText: warehousesSql,
            parameters: new { TenantId = tenantId },
            cancellationToken: ct);

        var rows = await connection.QueryAsync<WarehouseOptionDto>(cmd);
        return rows.AsList();
    }

    /// <summary>
    /// Binds VARCHAR(64) SKU parameters as fixed-size ANSI DbString to preserve SQL Server index seeks
    /// and prevent NVARCHAR implicit conversions or plan-cache bloat.
    /// </summary>
    private static DbString CreateAnsiSkuParam(string value) => new()
    {
        Value = value,
        IsAnsi = true,
        IsFixedLength = false,
        Length = 64
    };
}
