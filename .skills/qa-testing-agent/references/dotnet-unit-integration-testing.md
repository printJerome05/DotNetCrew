# .NET Unit & Integration Testing Playbook (`xUnit`, `NUnit`, `MSTest`, `WebApplicationFactory`, `Testcontainers`)

## Table of Contents
1. [Framework Idioms Across `xUnit`, `NUnit`, and `MSTest`](#1-framework-idioms-across-xunit-nunit-and-mstest)
2. [Arrange-Act-Assert, Naming, Test Data Builders & Anti-Over-Mocking](#2-arrange-act-assert-naming-test-data-builders--anti-over-mocking)
3. [Deterministic Clock & Async Testing (`TimeProvider` & `CancellationToken`)](#3-deterministic-clock--async-testing-timeprovider--cancellationtoken)
4. [ASP.NET Core `WebApplicationFactory<TEntryPoint>`: Auth & Service Overrides](#4-aspnet-core-webapplicationfactorytentrypoint-auth--service-overrides)
5. [Real Database Integration Testing with `Testcontainers` + `Respawn`](#5-real-database-integration-testing-with-testcontainers--respawn)

---

## 1. Framework Idioms Across `xUnit`, `NUnit`, and `MSTest`

Always inspect the target `.csproj` / `.vbproj` first and write idiomatic tests matching the installed framework:

| Capability | `xUnit` (v2 / v3) | `NUnit` (v3 / v4) | `MSTest` (v2 / v3) |
| :--- | :--- | :--- | :--- |
| **Single Test** | `[Fact]` | `[Test]` | `[TestMethod]` inside `[TestClass]` |
| **Parameterized Test** | `[Theory]` + `[InlineData(...)]` / `[MemberData]` | `[TestCase(...)]` / `[TestCaseSource]` | `[DataTestMethod]` + `[DataRow(...)]` / `[DynamicData]` |
| **Per-Test Setup / Cleanup** | Constructor + `IDisposable` / `IAsyncLifetime` | `[SetUp]` / `[TearDown]` | `[TestInitialize]` / `[TestCleanup]` |
| **Shared Expensive Fixture (DB/API)** | `IClassFixture<TFixture>` / `[Collection("Db")]` | `[OneTimeSetUp]` / `[SetUpFixture]` | `[ClassInitialize]` / `[AssemblyInitialize]` |
| **Default Isolation Model** | New class instance **per test method** | Single class instance reused by default (unless `[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]`) | New class instance **per test method** |

> **Critical `NUnit` Isolation Rule:** Because `NUnit` historically reuses one test fixture instance across `[Test]` methods, never store mutable state in private fields without resetting them in `[SetUp]`—or annotate `[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]` on NUnit 3.13+/4+ so parallel tests (`[Parallelizable(ParallelScope.All)]`) never corrupt each other!

---

## 2. Arrange-Act-Assert, Naming, Test Data Builders & Anti-Over-Mocking

### Crisp Naming & Single Behavioral Act
- Follow `MethodOrEndpoint_Scenario_ExpectedOutcome` (e.g., `ConfirmOrderAsync_InsufficientStock_ReturnsConflictWithoutChargingCard`).
- Keep **Arrange**, **Act**, and **Assert** visually distinct. Avoid `if` statements, `foreach` loops computing expected math with the exact same bug as production code, or catching exceptions manually instead of `await Assert.ThrowsAsync<DomainValidationException>(() => ...)`.
- **Hardcode concrete expected output values in `[InlineData]` / assertions!** Never copy production formulas into your test's `expected` calculation (`var expected = price * (1 - rate);` only proves `A == A`).

### Test Data Builders Over Fragile 18-Argument Helper Methods
When domain aggregates evolve, tests calling `new Order(1, 42, null, DateTime.UtcNow, true, 0m, "USD", ...)` break across 90 files whenever one constructor parameter changes. Use fluent **Test Data Builders** with sensible valid defaults so each test specifies **only** the properties relevant to its assertion:

```csharp
public sealed class InvoiceBuilder
{
    private int _customerId = 1001;
    private decimal _amount = 250.00m;
    private string _currency = "USD";
    private bool _isTaxExempt = false;

    public InvoiceBuilder ForCustomer(int id) { _customerId = id; return this; }
    public InvoiceBuilder WithAmount(decimal amount) { _amount = amount; return this; }
    public InvoiceBuilder TaxExempt() { _isTaxExempt = true; return this; }

    public Invoice Build() => Invoice.Create(_customerId, _amount, _currency, _isTaxExempt);
}
```

### The Anti-Over-Mocking Rule (Classical > Interaction-Heavy Tests)
- **DO NOT mock:** EF Core `DbContext` / `DbSet<T>`, Dapper `IDbConnection`, value objects, `IOptions<T>` (`Options.Create(new BillingOptions { ... })` is cleaner and real!), `IMemoryCache` (`new MemoryCache(new MemoryCacheOptions())`), or `ILogger<T>` (`NullLogger<T>.Instance` unless asserting a security audit log).
- **DO mock or fake (`NSubstitute` / `Moq` / hand-rolled `Fake*`):** External HTTP payment/shipping APIs (or intercept `HttpClient` via a custom `HttpMessageHandler` stub—never mock `HttpClient` itself because `GetAsync`/`PostAsJsonAsync` are non-virtual extension/wrapper methods around `SendAsync`!), email/SMS dispatchers, and hardware COM interfaces.

---

## 3. Deterministic Clock & Async Testing (`TimeProvider` & `CancellationToken`)

### `Microsoft.Extensions.Time.Testing.FakeTimeProvider` (`.NET 8+` & `.NET Fx` via NuGet!)
Note that `Microsoft.Extensions.TimeProvider` and `Microsoft.Extensions.TimeProvider.Testing` target **`netstandard2.0` as well as `net8.0+`**, meaning they work cleanly in **both modern `.NET` and legacy `.NET Framework 4.7.2/4.8`**!

```csharp
// Testing Retry / PeriodicTimer / Cache Expiration in < 2ms without waiting real wall-clock seconds:
var fakeTime = new FakeTimeProvider(new DateTimeOffset(2026, 6, 15, 8, 30, 0, TimeSpan.Zero));
fakeTime.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"));

var tokenService = new SlidingSessionValidator(fakeTime);
SessionTicket ticket = tokenService.IssueTicket(userId: "usr_99");

fakeTime.Advance(TimeSpan.FromMinutes(29));
Assert.True(tokenService.ValidateAndSlide(ticket)); // Slides window forward 30m

fakeTime.Advance(TimeSpan.FromMinutes(31));
Assert.False(tokenService.ValidateAndSlide(ticket)); // Deterministically expired!
```

### Verifying `CancellationToken` Propagation
For async repository and API endpoints, include a fast cancellation contract test passing an already-cancelled token (`using var cts = new CancellationTokenSource(); cts.Cancel();`) and asserting `await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.ExportReportAsync(cts.Token));` (`TaskCanceledException` inherits from `OperationCanceledException`, so `ThrowsAnyAsync` handles both cleanly!).

---

## 4. ASP.NET Core `WebApplicationFactory<TEntryPoint>`: Auth & Service Overrides

Integration tests using `Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program>` spin up the **real Kestrel in-memory `TestServer` pipeline**—exercising routing, model binding, JSON serialization, `FluentValidation`, `ProblemDetails` exception handlers, `[Authorize]` policies, and DI lifetimes!

### Exposing `Program` Safely for Minimal APIs
In top-level `Program.cs` projects, add `public partial class Program { }` at the bottom of `Program.cs` (or `<InternalsVisibleTo Include="MyApp.IntegrationTests" />` in `.csproj`) so `WebApplicationFactory<Program>` can reference the entry point cleanly.

### Deterministic Test Authentication Handler (Bypassing External OIDC/JWT Servers Without Disabling `[Authorize]`)
Never strip `[Authorize]` attributes to make tests pass! Instead, register a test authentication scheme that injects realistic `Claim` principals (`sub`, `role`, `tenant_id`) per request header:

```csharp
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "IntegrationTestScheme";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-User", out var userId))
            return Task.FromResult(AuthenticateResult.NoResult()); // Allows testing 401 Unauthorized!

        string role = Request.Headers.TryGetValue("X-Test-Role", out var r) ? r.ToString() : "Clerk";
        string tenant = Request.Headers.TryGetValue("X-Test-Tenant", out var t) ? t.ToString() : "tenant-a";

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, role),
            new Claim("tenant_id", tenant)
        };
        var identity = new ClaimsIdentity(claims, SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

public sealed class ApiIntegrationFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            // 1. Override Auth Scheme while preserving real Authorization Policies
            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
            }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });

            // 2. Point DbContext to isolated test database (Testcontainers / LocalDB / SQLite file)
            var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
            if (descriptor is not null) services.Remove(descriptor);
            services.AddDbContext<AppDbContext>(opt => opt.UseSqlServer(connectionString));
        });
    }
}
```
Notice the crucial test design benefit: requests **without** `X-Test-User` return `AuthenticateResult.NoResult()`, letting the exact same factory verify **`401 Unauthorized`**, **`403 Forbidden`** (`X-Test-Role: Viewer`), **cross-tenant `404` isolation** (`X-Test-Tenant: tenant-b`), and **`201 Created` happy paths**!

---

## 5. Real Database Integration Testing with `Testcontainers` + `Respawn`

### Why `EF Core InMemory` Provider Fails Real Data Verification
`Microsoft.EntityFrameworkCore.InMemory` does **not** enforce relational foreign keys, unique filtered indexes, `RowVersion` concurrency tokens, SQL transactions, or raw Dapper / `FromSqlInterpolated` queries.
- **When Docker is running:** Use `Testcontainers.MsSql` or `Testcontainers.PostgreSql` once per xUnit `[CollectionDefinition]` (`IAsyncLifetime`) so the entire test assembly shares one real container started in ~3-5 seconds.
- **When Docker is unavailable on Windows dev/CI hosts:** Use SQL Server `(localdb)\MSSQLLocalDB` with a unique test database name (`AppTests_<Guid>`) dropped in `DisposeAsync`, or **SQLite relational in-memory mode** (`new SqliteConnection("DataSource=:memory:")` kept open for the fixture lifetime—unlike `EF InMemory`, SQLite enforces real SQL syntax, foreign keys, and transactions!).

### Sub-15ms Table Cleanup Between Tests Using `Respawn`
Dropping and re-migrating a SQL database before every `[Fact]` takes seconds per test. Instead, migrate **once** in `InitializeAsync()`, create a `Respawner` checkpoint excluding `__EFMigrationsHistory`, and call `await _respawner.ResetAsync(conn)` before each test to intelligently delete only dirty tables in topological FK order in **< 15 ms**!

```csharp
_respawner = await Respawner.CreateAsync(dbConnection, new RespawnerOptions
{
    TablesToIgnore = new Respawn.Graph.Table[] { "__EFMigrationsHistory" },
    DbAdapter = DbAdapter.SqlServer
});
```
Always assert persisted state using a **brand-new `DbContext` scope** (`using var verifyScope = factory.Services.CreateScope();`) rather than reading back from the same `DbContext` instance that called `SaveChangesAsync()`—otherwise you are only reading EF Core's first-level identity map in RAM instead of proving the columns actually round-tripped to SQL!
