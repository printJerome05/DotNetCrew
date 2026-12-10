# Backend Vertical Slice Readiness Checklist

Copy this checklist into `./scratch/<feature-name>-slice.md` when designing or reviewing a multi-endpoint backend slice.

## 1. Contract & Transport Boundary
- [ ] Route group, HTTP verb, and version (`/api/v1/...`) align with `_shared/blackboard/03-contracts.md` (if present).
- [ ] Request and Response payloads use dedicated immutable DTOs (zero EF Core entities or `DataTable` instances returned directly).
- [ ] Minimal API handlers return `TypedResults.*` (`Results<Ok<TDto>, NotFound, ValidationProblem>`) or Controllers use `[ProducesResponseType]` + `ActionResult<TDto>`.
- [ ] Input validation runs before domain/DB logic (`DataAnnotations` / `FluentValidation` / `ValidationProblemDetails` HTTP 400/422).

## 2. Error Handling, Cancellation & DI Lifetimes
- [ ] Unhandled and domain exceptions map to RFC 9457 `ProblemDetails` via `IExceptionHandler` (no stack traces or SQL text leaked).
- [ ] `CancellationToken` flows from endpoint/worker signature into every async DB, cache, and outbound HTTP call.
- [ ] Zero `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()` sync-over-async blocking calls.
- [ ] Any `BackgroundService` / `Singleton` resolves `Scoped` services (`DbContext`, repositories) inside `IServiceScopeFactory.CreateAsyncScope()`.

## 3. Resilience, Security & Observability
- [ ] Outbound HTTP calls use `IHttpClientFactory` + `AddStandardResilienceHandler()` (and disable retries on non-idempotent POSTs unless guarded by `Idempotency-Key`).
- [ ] Explicit AuthZ policy attached (`.RequireAuthorization(...)` / `[Authorize(Policy = ...)]`) plus resource/tenant ownership verification (IDOR check).
- [ ] Cache keys (`HybridCache` / `OutputCache`) partition strictly by `TenantId` / principal scope.
- [ ] Structured `ILogger` message templates used (`{OrderId}`, `{TenantId}`) with zero secrets or raw PII logged.
- [ ] `scripts/Test-BackendAntiPatterns.ps1` reports `0` issues across modified `.cs` and `.vb` files.
