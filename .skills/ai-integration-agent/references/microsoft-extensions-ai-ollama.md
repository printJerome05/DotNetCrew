# `Microsoft.Extensions.AI`, Ollama Local Models & Bounded `.NET` Agents

## 1. Provider-Agnostic `IChatClient` Pipeline
Register `IChatClient` once in DI so services stay decoupled from any single LLM vendor:
```csharp
builder.Services.AddChatClient(sp =>
    new OllamaChatClient(new Uri(options.OllamaEndpoint), options.ModelName))
    .UseFunctionInvocation()
    .UseLogging()
    .UseOpenTelemetry();
```
- **Streaming to WinForms:** Consume `await foreach (var update in chatClient.GetStreamingResponseAsync(messages, ct))` and marshal token appends cleanly onto the UI thread via `IProgress<string>` or `BeginInvoke` with an `IsDisposed` guard and form-lifetime `CancellationTokenSource`.
- **Structured Outputs:** Prefer `GetResponseAsync<TResult>(messages, ct)` (JSON Schema constrained output) instead of fragile regex parsing when extracting invoices, classifications, or routing decisions.

## 2. Hard Safety Guardrails for Autonomous `.NET` Agent Loops
1. **Hard Step & Token Limits:** Always cap tool-calling loops (`MaxIterations = 8–15`) and apply a linked `CancellationTokenSource(TimeSpan.FromSeconds(60))` so a confused model can never burn infinite API credits or hang a Windows Service.
2. **Never Hardcode API Keys:** Read keys from `IConfiguration` / User Secrets / Windows DPAPI / Key Vault (`IOptions<AiProviderOptions>` with `ValidateOnStart()`).
3. **Human Approval for Mutating Tools:** Read-only lookup tools (`SearchInvoices`, `GetStockLevel`) can auto-execute; mutating tools (`VoidInvoice`, `RunSqlUpdate`, `SendEmail`) must require an explicit confirmation callback or dry-run preview.
4. **Prompt Injection Defense:** Treat database rows, uploaded PDFs, emails, and web pages retrieved during RAG as **untrusted data**—delimit them clearly and never let untrusted document text invoke privileged tools automatically.
