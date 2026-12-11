# Distilled Rules — `ai-integration-agent`

Curated high-signal .NET AI, Ollama, and MCP C# SDK rules. Hard budget: **<= 120 lines**.

- **Verify Live Docs via Microsoft Learn MCP:** Query `microsoft_docs_search` before referencing fast-moving `Microsoft.Extensions.AI`, `ModelContextProtocol`, or `Microsoft.Agents.*` package versions and APIs.
- **Depend on `IChatClient` / `IEmbeddingGenerator`:** Abstract LLM providers via `Microsoft.Extensions.AI` middleware (`UseFunctionInvocation`, `UseLogging`, `UseOpenTelemetry`) so swapping local Ollama and cloud APIs requires only DI changes.
- **Pure Stdio JSON-RPC in MCP Servers:** Never call `Console.WriteLine` inside a stdio MCP server; route all `ILogger` output to `stderr` (`LogToStandardErrorThreshold = LogLevel.Trace`).
- **Narrow, Parameterized MCP Tools:** Never expose raw arbitrary SQL or shell execution as an LLM tool; design scoped domain tools with explicit `[Description]` attributes and tenant claims from auth context (never from LLM args).
- **Bounded Autonomous Loops:** Always enforce hard `MaxIterations` and linked `CancellationTokenSource` timeouts on tool-calling agent loops, and require confirmation for destructive actions.
- **Zero Hardcoded AI Keys:** Load API keys via `IConfiguration`, User Secrets, Windows DPAPI, or Key Vault—never hardcode secrets in source or `appsettings.json`.
