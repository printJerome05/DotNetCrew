# `backend-dotnet-agent` — Distilled Rules (<= 120 Lines)

## HTTP API & Contract Discipline
- Never serialize EF Core entities or `DataTable` objects directly from endpoints; project into explicit immutable Request/Response DTOs to prevent over-posting, lazy-loading traps, and schema coupling.
- Standardize API failure responses on RFC 9457 `ProblemDetails` via `AddProblemDetails()` + `IExceptionHandler` so clients receive deterministic HTTP status codes and `traceId` metadata without leaked stack traces.
- Return `TypedResults.*` (`Results<Ok<TDto>, NotFound, ValidationProblem>`) from Minimal APIs so OpenAPI schemas and unit test assertions stay strongly typed at compile time.
- Enforce exact ASP.NET Core middleware order: `UseForwardedHeaders` -> `UseExceptionHandler` -> `UseHttpsRedirection` -> `UseStaticFiles` -> `UseRouting` -> `UseCors` -> `UseRateLimiter` -> `UseAuthentication` -> `UseAuthorization` -> `UseOutputCache` -> `MapEndpoints`.

## Async, Cancellation & DI Lifetimes
- Accept `CancellationToken` on every async HTTP endpoint, SignalR hub method, gRPC handler, and worker loop, forwarding it into EF Core, Dapper (`CommandDefinition`), and `HttpClient` calls.
- Never block threads with `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()` in request or worker code; keep async pipelines end-to-end (`async Task` / `Async Function ... As Task`).
- Never inject `Scoped` services (`DbContext`, repositories, `UnitOfWork`) into `Singleton` services or `BackgroundService` constructors; inject `IServiceScopeFactory` and open a fresh scope per tick or work item.

## Outbound Resilience, Caching & AuthZ
- Never instantiate `new HttpClient()` (`New HttpClient()`) per call; register clients with `IHttpClientFactory` + `AddStandardResilienceHandler()` (and disable automatic retries on non-idempotent POSTs unless an `Idempotency-Key` header is sent).
- Partition every `HybridCache` and `OutputCache` key/tag by `TenantId` (or user scope) so multi-tenant data never bleeds across customers.
- Combine route-level policy authorization (`RequireAuthorization`) with resource/tenant ownership checks inside handlers to prevent IDOR vulnerabilities.
- Validate configuration at startup via `AddOptions<T>().BindConfiguration(...).ValidateDataAnnotations().ValidateOnStart()`.

## Console, Workers & Polyglot VB.NET Parity
- Replace fire-and-forget `Task.Run` in controllers with bounded `System.Threading.Channels` queues backed by a `BackgroundService` consumer (or durable DB Outbox when crash recovery is required).
- Resolve relative file paths in Windows Services via `AppContext.BaseDirectory`, never `Environment.CurrentDirectory` (which defaults to `C:\Windows\System32` under SCM).
- In legacy `.NET Framework 4.x` C# and VB.NET `ServiceBase.OnStart`, launch the background worker task and return within seconds to avoid SCM Error 1053 startup timeouts.
