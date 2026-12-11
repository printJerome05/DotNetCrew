# Building Custom `.NET` MCP Servers with the Official C# SDK

## 1. Critical Stdio Rule: Keep `stdout` 100% Pure JSON-RPC
When building a local stdio MCP server (`WithStdioServerTransport()`), **every byte written to `stdout` is parsed as JSON-RPC by the MCP host (Antigravity, VS Code, Visual Studio, Claude Desktop)**.
- Route all logs strictly to `stderr`:
  ```csharp
  builder.Logging.AddConsole(o =>
  {
      o.LogToStandardErrorThreshold = LogLevel.Trace;
  });
  ```
- **Never** call `Console.WriteLine(...)` anywhere inside a stdio MCP server or referenced library!

## 2. Clean Tool Definitions (`[McpServerToolType]`)
```csharp
[McpServerToolType]
public sealed class InventoryMcpTools(IInventoryReadRepository repo)
{
    [McpServerTool, Description("Looks up current stock quantity for a specific SKU and warehouse code.")]
    public async Task<StockLookupDto?> GetStockBySkuAsync(
        [Description("Exact product SKU, e.g. SKU-00142")] string sku,
        [Description("Warehouse code, e.g. WH-MAIN")] string warehouseCode,
        CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sku);
        ArgumentException.ThrowIfNullOrWhiteSpace(warehouseCode);
        return await repo.GetStockAsync(sku, warehouseCode, ct);
    }
}
```

## 3. Streamable HTTP Hosting (Remote Enterprise MCP)
- Prefer **Streamable HTTP** (`/mcp` endpoint) over deprecated legacy HTTP+SSE (`/sse`).
- Protect remote enterprise MCP endpoints with OAuth2/JWT `[Authorize]` policies and per-tenant claim checks—never derive `TenantId` from an LLM tool argument!
- Prefix MCP server names in `mcp_config.json` (e.g., `dotnet-crew-inventory`) to avoid global tool-name collisions across plugins.
