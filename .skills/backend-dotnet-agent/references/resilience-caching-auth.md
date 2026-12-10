# Outbound Resilience, Caching, AuthN/AuthZ & Observability

## Table of Contents
1. [HttpClient Hygiene & Standard Resilience Pipelines](#1-httpclient-hygiene--standard-resilience-pipelines)
2. [Legacy .NET Framework 4.x HttpClient Pooling](#2-legacy-net-framework-4x-httpclient-pooling)
3. [Caching Architecture: `HybridCache` & `OutputCache`](#3-caching-architecture-hybridcache--outputcache)
4. [Authentication & Authorization (JWT, OIDC, Cookies & Resource AuthZ)](#4-authentication--authorization-jwt-oidc-cookies--resource-authz)
5. [Structured Logging & OpenTelemetry Observability](#5-structured-logging--opentelemetry-observability)

---

## 1. HttpClient Hygiene & Standard Resilience Pipelines

### Why `new HttpClient()` Kills Servers
Instantiating `using var client = new HttpClient()` per call disposes only the managed wrapper while the underlying `SocketsHttpHandler` / `HttpClientHandler` socket remains trapped in OS `TIME_WAIT` (~240s on Windows). Conversely, a naive `static HttpClient` with default settings caches DNS entries forever and fails during blue/green or cloud DNS failover.

### Modern .NET (`IHttpClientFactory` + `Microsoft.Extensions.Http.Resilience`)
Prefer `Microsoft.Extensions.Http.Resilience` (built on Polly v8) over deprecated `Microsoft.Extensions.Http.Polly`:

```csharp
builder.Services
    .AddHttpClient<IShippingCarrierClient, ShippingCarrierClient>(client =>
    {
        client.BaseAddress = new Uri(
            builder.Configuration["ShippingCarrier:BaseUrl"]
            ?? throw new InvalidOperationException("Missing ShippingCarrier:BaseUrl"));
        client.DefaultRequestHeaders.Accept.Add(new("application/json"));
    })
    .AddStandardResilienceHandler(options =>
    {
        options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(25);
        options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(6);
        options.Retry.MaxRetryAttempts = 3;
        options.Retry.UseJitter = true;
        // CRITICAL: Only retry non-idempotent POST/DELETE if an Idempotency-Key header is guaranteed!
        options.Retry.DisableForUnsafeHttpMethods();
        options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
    });
```

**Typed Client Lifetime Trap:** `AddHttpClient<TInterface, TImpl>()` registers `TImpl` as **Transient**. Never store `TImpl` inside a `Singleton` service field—doing so defeats `IHttpClientFactory`'s 2-minute handler rotation! Inside a `Singleton` or `BackgroundService`, inject `IHttpClientFactory` directly (`factory.CreateClient("ShippingCarrier")`) or resolve `TImpl` inside a per-tick `IServiceScope`.

---

## 2. Legacy .NET Framework 4.x HttpClient Pooling

In `.NET Framework 4.7.2`/`4.8` apps without `Microsoft.Extensions.Http`:
1. Declare **one** `private static readonly HttpClient` (`Private Shared ReadOnly` in VB.NET) per downstream base address.
2. Configure `ServicePointManager` DNS lease rotation and TLS 1.2+ at startup:

```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports System.Net
Imports System.Net.Http

Public NotInheritable Class TaxGatewayClient
    Private Shared ReadOnly SharedClient As HttpClient = CreateClient()

    Private Shared Function CreateClient() As HttpClient
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 Or CType(12288, SecurityProtocolType) ' TLS 1.2 + 1.3 when supported
        Dim baseUri As New Uri("https://tax.internal.contoso.com/")
        Dim sp As ServicePoint = ServicePointManager.FindServicePoint(baseUri)
        sp.ConnectionLeaseTimeout = 120000 ' Rotate pooled TCP connections every 2 minutes for DNS changes
        Return New HttpClient() With {
            .BaseAddress = baseUri,
            .Timeout = TimeSpan.FromSeconds(15)
        }
    End Function
End Class
```
3. Never mutate `SharedClient.DefaultRequestHeaders` per request (not thread-safe!); construct a per-call `HttpRequestMessage` and attach per-request `Authorization` / `X-Correlation-Id` headers on `request.Headers`.

---

## 3. Caching Architecture: `HybridCache` & `OutputCache`

### Application Data Caching with `HybridCache` (.NET 9+ / `Microsoft.Extensions.Caching.Hybrid`)
Replaces raw `IMemoryCache` + `IDistributedCache` boilerplate because raw caches suffer from **cache stampedes** (100 concurrent requests miss an expired key simultaneously and hammer SQL Server with 100 identical expensive aggregations):

```csharp
builder.Services.AddHybridCache(options =>
{
    options.DefaultEntryOptions = new HybridCacheEntryOptions
    {
        Expiration = TimeSpan.FromMinutes(10),
        LocalCacheExpiration = TimeSpan.FromMinutes(2)
    };
});

// Stampede-safe single-flight fetch + tag-based invalidation:
public async Task<CatalogSummaryDto> GetCatalogAsync(Guid tenantId, CancellationToken ct) =>
    await hybridCache.GetOrCreateAsync(
        key: $"catalog:{tenantId}:summary",
        factory: async cancel => await repository.LoadCatalogSummaryAsync(tenantId, cancel),
        tags: [$"tenant:{tenantId}", "catalog"],
        cancellationToken: ct);

// On write mutation, evict cleanly across L1 + L2:
await hybridCache.RemoveByTagAsync($"tenant:{tenantId}", ct);
```

- **Multi-Tenant Cache Key Rule:** Every cache key and tag MUST include `tenantId` (or user scope if personalized). Omitting tenant scope leaks Customer A's pricing or PII directly to Customer B.

### HTTP Response Caching with `OutputCache` (.NET 7+)
- Prefer server-controlled `OutputCache` over legacy `ResponseCache` (which merely sets client headers and trusts `Cache-Control` from browsers).
- **Security Invariant:** Place `app.UseOutputCache()` **after** `UseAuthentication()` and `UseAuthorization()`, and vary by relevant headers/claims (`VaryByValue` on tenant claim) if caching authenticated read endpoints. Never output-cache endpoints returning user-specific data under a shared global key.

---

## 4. Authentication & Authorization (JWT, OIDC, Cookies & Resource AuthZ)

### Scheme Selection
- **BFF / Razor MVC / Server-Rendered Web:** SameSite=`Lax`/`Strict`, `HttpOnly`, `Secure` Cookie Authentication paired with OIDC (`OpenIdConnect`) and anti-forgery validation on all mutating endpoints.
- **Service-to-Service & First-Party Mobile/API Clients:** JWT Bearer (`AddJwtBearer`) with strict validation of `ValidateIssuer = true`, `ValidateAudience = true`, `ValidateLifetime = true`, `ValidateIssuerSigningKey = true`, and tight `ClockSkew = TimeSpan.FromMinutes(1)` (default 5 minutes is often overly permissive).

### Deny-by-Default + Policy-Based AuthZ
Configure a fallback policy so forgetting `[Authorize]` or `.RequireAuthorization()` on a new endpoint fails closed instead of exposing data anonymously:

```csharp
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build())
    .AddPolicy("FinanceApprover", policy =>
        policy.RequireRole("FinanceManager", "Controller")
              .RequireClaim("mfa_verified", "true"));
```
*(Explicitly mark `/health/live` and public `/auth/login` routes with `.AllowAnonymous()`.)*

### Preventing IDOR via Resource-Based Authorization (`IAuthorizationService`)
Role checks (`[Authorize(Roles = "Customer")]`) prove *who* the caller is, NOT *whether they own Order #9842*! Always enforce ownership either inside the SQL/EF query (`WHERE Id = @id AND TenantId = @currentTenantId`) or via an `AuthorizationHandler<OperationAuthorizationRequirement, Order>`:

```csharp
var authResult = await authorizationService.AuthorizeAsync(User, order, Operations.Approve);
if (!authResult.Succeeded)
{
    return TypedResults.Forbid();
}
```

---

## 5. Structured Logging & OpenTelemetry Observability

- **Message Templates, Never String Interpolation:**
  - BAD: `_logger.LogInformation($"Processed order {orderId} for {tenantId}");` (allocates strings even when log level is disabled and destroys structured JSON property indexing).
  - GOOD: `_logger.LogInformation("Processed order {OrderId} for {TenantId}", orderId, tenantId);` (or `[LoggerMessage]` source-generated methods on hot paths).
- **Zero Secrets or Raw PII in Logs:** Never log bearer tokens, passwords, `Authorization` headers, connection strings, credit cards, or full SSNs. Use `Microsoft.Extensions.Compliance.Redaction` or explicit DTO log projections.
- **OpenTelemetry (`OpenTelemetry.Extensions.Hosting`):** Wire `WithTracing` (`AddAspNetCoreInstrumentation`, `AddHttpClientInstrumentation`, `AddSqlClientInstrumentation`) and `WithMetrics` (`AddRuntimeInstrumentation`, custom `Meter` counters/histograms) so W3C `traceparent` headers correlate every HTTP request through outbound resilience retries and SQL queries end-to-end.
