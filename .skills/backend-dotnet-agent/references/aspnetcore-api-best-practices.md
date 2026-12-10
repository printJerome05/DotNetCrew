# ASP.NET Core API & MVC Backend Best Practices

## Table of Contents
1. [Choosing Endpoint Style: Minimal APIs vs Controllers vs FastEndpoints](#1-choosing-endpoint-style-minimal-apis-vs-controllers-vs-fastendpoints)
2. [Clean Architecture vs Vertical Slice Boundaries](#2-clean-architecture-vs-vertical-slice-boundaries)
3. [RFC 9457 ProblemDetails & Global IExceptionHandler](#3-rfc-9457-problemdetails--global-iexceptionhandler)
4. [Middleware Pipeline Ordering](#4-middleware-pipeline-ordering)
5. [CancellationToken Propagation End-to-End](#5-cancellationtoken-propagation-end-to-end)
6. [Strongly Typed Configuration & Startup Validation](#6-strongly-typed-configuration--startup-validation)
7. [OpenAPI, Scalar, API Versioning & Rate Limiting](#7-openapi-scalar-api-versioning--rate-limiting)
8. [Real-Time & High-Throughput RPC: SignalR & gRPC](#8-real-time--high-throughput-rpc-signalr--grpc)
9. [Polyglot C# Host + VB.NET Business Layer Integration](#9-polyglot-c-host--vbnet-business-layer-integration)

---

## 1. Choosing Endpoint Style: Minimal APIs vs Controllers vs FastEndpoints

Match the existing solution convention first; for greenfield `net8.0+` services, select deliberately:

| Criterion | Minimal APIs (`MapGroup`) | MVC / API Controllers | FastEndpoints (REPR) |
| :--- | :--- | :--- | :--- |
| **Throughput & Startup** | Lowest overhead, Native AOT friendly | Slightly heavier action-invoker metadata | Near-Minimal API speed (source-generated) |
| **Organization** | Best grouped via `IEndpointRouteBuilder` extension classes per slice | Familiar controller-per-aggregate; risk of bloated "God Controllers" | Strict 1-Endpoint-1-File Request-Endpoint-Response (REPR) discipline |
| **Filters & Model Binding** | `IEndpointFilter`, `TypedResults` (compile-time OpenAPI return types) | Rich `IActionFilter`, MVC Razor Views, `[FromForm]`/complex binders | Built-in `FluentValidation` pipeline & preprocessor hooks |
| **When to Choose** | Default for greenfield JSON APIs & microservices on .NET 8/9/10 | Required when serving Razor Views (`Controller`), OData, or existing Controller repos | Ideal for large API teams wanting enforced Vertical Slice file isolation |

### TypedResults Minimal API Group Pattern (.NET 8+)
Always return `Results<Ok<TDto>, NotFound, ValidationProblem>` (`TypedResults.*`) instead of untyped `IResult` so OpenAPI metadata is inferred at compile time and unit tests can assert exact result types without spinning up HTTP serialization:

```csharp
public static class InvoiceEndpoints
{
    public static RouteGroupBuilder MapInvoiceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/invoices")
            .WithTags("Invoices")
            .RequireAuthorization("InvoicesReadWrite")
            .RequireRateLimiting("ApiPerTenant");

        group.MapGet("/{id:guid}", GetInvoiceByIdAsync);
        group.MapPost("/", CreateInvoiceAsync);
        return group;
    }

    public static async Task<Results<Ok<InvoiceResponse>, NotFound>> GetInvoiceByIdAsync(
        Guid id,
        IInvoiceQueries queries,
        CancellationToken ct)
    {
        var dto = await queries.GetByIdAsync(id, ct);
        return dto is not null ? TypedResults.Ok(dto) : TypedResults.NotFound();
    }
}
```

---

## 2. Clean Architecture vs Vertical Slice Boundaries

- **Vertical Slice Architecture (Preferred for Feature Velocity):** Group `CreateInvoiceEndpoint.cs`, `CreateInvoiceRequest.cs`, `CreateInvoiceValidator.cs`, and `CreateInvoiceHandler.cs` under `Features/Invoices/CreateInvoice/`. Changes to one feature touch a single folder rather than 5 horizontal class libraries.
- **Clean / Onion Architecture (Preferred for Multi-Host Domain Reuse):** When the exact same domain rules drive an ASP.NET Core API, a Windows Service, and a WinForms/VB.NET thick client, keep `Domain` (zero infrastructure NuGet dependencies) and `Application` (use-case interfaces + DTOs) independent of `Infrastructure` (EF Core, Dapper, SMTP, S3) and `Web` (HTTP transport).
- **Anti-Pattern — Leaky Transport Types:** Never pass `HttpContext`, `IFormFile`, or `ControllerBase` into Application/Domain services. Extract streams, claims (`TenantId`, `UserId`), and primitives at the HTTP boundary.

---

## 3. RFC 9457 ProblemDetails & Global IExceptionHandler

Never scatter `try { ... } catch (Exception ex) { return BadRequest(ex.Message); }` across controllers—doing so leaks internal SQL/file paths to attackers and returns HTTP 400 for 500-class server faults.

In `.NET 8+`, combine `AddProblemDetails()` with chained `IExceptionHandler` implementations:

```csharp
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Instance = $"{ctx.HttpContext.Request.Method} {ctx.HttpContext.Request.Path}";
        ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier;
    };
});
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
```

```csharp
public sealed class DomainExceptionHandler(ILogger<DomainExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        var (status, title) = exception switch
        {
            EntityNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            ConcurrencyConflictException => (StatusCodes.Status409Conflict, "Concurrency conflict"),
            DomainRuleViolationException => (StatusCodes.Status422UnprocessableEntity, "Business rule violation"),
            _ => (0, string.Empty)
        };

        if (status == 0)
        {
            logger.LogError(exception, "Unhandled exception on {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);
            return false; // Let default ProblemDetails middleware render safe 500 payload
        }

        httpContext.Response.StatusCode = status;
        await httpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
            .TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                Exception = exception,
                ProblemDetails = new ProblemDetails
                {
                    Status = status,
                    Title = title,
                    Detail = exception.Message
                }
            });
        return true;
    }
}
```

---

## 4. Middleware Pipeline Ordering

Order matters because request processing flows top-down and response headers flow bottom-up:

```csharp
if (!app.Environment.IsDevelopment())
{
    app.UseForwardedHeaders(); // Must run FIRST behind IIS / Nginx / YARP / Azure App Service
    app.UseHsts();
}

app.UseExceptionHandler();     // Catches faults from all downstream middleware
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseCors("ExplicitOrigins"); // Must sit between UseRouting and Auth/Endpoints
app.UseRateLimiter();
app.UseAuthentication();       // Populates HttpContext.User BEFORE UseAuthorization
app.UseAuthorization();
app.UseOutputCache();          // Only cache AFTER auth checks unless explicitly anonymous!

app.MapHealthChecks("/health/live");
app.MapControllers();
app.MapInvoiceEndpoints();
```

---

## 5. CancellationToken Propagation End-to-End

Every async Controller action and Minimal API delegate that performs I/O should accept `CancellationToken ct` and pass it downstream:
- **Controller:** `public async Task<ActionResult<OrderDto>> GetOrder(int id, CancellationToken ct)`
- **When NOT to cancel mid-flight:** If a mutating command has already charged an external payment gateway and is writing the local audit receipt, use a bounded timeout token or outbox pattern rather than aborting on client browser disconnect mid-commit—always wrap multi-step DB writes in an atomic transaction so cancellation rolls back cleanly.

---

## 6. Strongly Typed Configuration & Startup Validation

Avoid injecting `IConfiguration` into business classes (`_config["Stripe:TimeOut"]` fails silently on typos). Bind dedicated options classes and validate on boot:

```csharp
public sealed class PaymentGatewayOptions
{
    public const string SectionName = "PaymentGateway";

    [Required, Url]
    public string BaseUrl { get; init; } = string.Empty;

    [Range(1, 120)]
    public int TimeoutSeconds { get; init; } = 15;
}

builder.Services
    .AddOptions<PaymentGatewayOptions>()
    .BindConfiguration(PaymentGatewayOptions.SectionName)
    .ValidateDataAnnotations()
    .Validate(o => !o.BaseUrl.EndsWith("/"), "BaseUrl must not have a trailing slash.")
    .ValidateOnStart();
```

Choose the right consumer wrapper:
- `IOptions<T>`: Singleton snapshot read once at startup (fastest, immutable).
- `IOptionsSnapshot<T>`: Scoped per HTTP request—picks up `appsettings.json` / Vault reloads cleanly within a request without changing mid-request.
- `IOptionsMonitor<T>`: Singleton with `.CurrentValue` and `.OnChange(...)` listener for `BackgroundService` singletons.

---

## 7. OpenAPI, Scalar, API Versioning & Rate Limiting

- **OpenAPI & Scalar (.NET 9/10):** Prefer built-in `builder.Services.AddOpenApi()` + `app.MapOpenApi()` paired with `app.MapScalarApiReference()` (in Development or auth-gated internal environments). On `.NET 8`, `Swashbuckle.AspNetCore` or `NSwag` remain standard. Ensure XML docs or `.WithSummary(...)` + `ProducesProblem` metadata document 400/401/403/404/409/429 responses.
- **API Versioning (`Asp.Versioning.Http`):** Version explicitly via URL segment (`/api/v1/...`) or header (`Api-Version: 1.0`), reporting `ReportApiVersions = true` (`api-supported-versions` / `api-deprecated-versions` headers) so integrators get deprecation telemetry before breaking changes ship.
- **Built-in Rate Limiting (`Microsoft.AspNetCore.RateLimiting`):** Partition rate limiters by authenticated tenant/user claim (falling back to client IP for anonymous login routes, respecting validated `X-Forwarded-For` via `ForwardedHeadersMiddleware`—never trust raw spoofed headers directly!), returning `429 Too Many Requests` with a `Retry-After` header and `ProblemDetails` body.

---

## 8. Real-Time & High-Throughput RPC: SignalR & gRPC

- **SignalR Hubs:**
  - Prefer strongly typed `Hub<IClientContract>` interfaces so magic-string `SendAsync("ReceiveOrderUpdate", ...)` typos become compile-time errors.
  - Keep Hub methods thin; Hub instances are **transient per invocation**—never store mutable state on fields of a `Hub` subclass! Use `IHubContext<OrderHub, IOrderClient>` inside background workers or command handlers to broadcast updates.
  - When scaling beyond 1 server instance, configure Redis backplane (`AddStackExchangeRedis`) or Azure SignalR Service plus sticky negotiations.
- **gRPC Services (`Grpc.AspNetCore`):**
  - Ideal for low-latency service-to-service communication and server/bidirectional streaming.
  - Propagate `ServerCallContext.CancellationToken` and deadlines (`context.Deadline`), map domain errors to `RpcException(new Status(StatusCode.NotFound, ...))`, and enable gRPC health checks (`Grpc.HealthCheck`).

---

## 9. Polyglot C# Host + VB.NET Business Layer Integration

In enterprise solutions combining a C# ASP.NET Core Web API project with VB.NET domain/application libraries (or legacy ASP.NET Web API 2 in VB.NET):

```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports System.Threading
Imports System.Threading.Tasks

Public Interface ILedgerPostingService
    Function PostBatchAsync(
        request As PostBatchRequest,
        Optional cancellationToken As CancellationToken = Nothing) As Task(Of PostBatchResult)
End Interface
```

- Register VB.NET implementations in C# `Program.cs` DI just like C# classes (`builder.Services.AddScoped<ILedgerPostingService, LedgerPostingService>()`).
- In legacy `.NET Framework 4.8` VB.NET Web API 2 (`Inherits ApiController`), always return `Task(Of IHttpActionResult)`, bind `CancellationToken` as an action parameter, and register an `ExceptionLogger` + `ExceptionFilterAttribute` that returns structured JSON error envelopes instead of `HttpResponseException` HTML yellow screens.
