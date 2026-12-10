# .NET Architecture Decision Matrix & Reference Guide

Use this reference when selecting project topology, desktop/web UI separation patterns, hybrid data access strategies, or legacy modernization seams for C# and VB.NET systems.

## Table of Contents
1. [Quick Architecture Decision Matrix](#1-quick-architecture-decision-matrix)
2. [Clean Architecture vs. Vertical Slice vs. Modular Monolith](#2-clean-architecture-vs-vertical-slice-vs-modular-monolith)
3. [Desktop UI Patterns: WinForms MVP vs. Modern WinForms/WPF MVVM](#3-desktop-ui-patterns-winforms-mvp-vs-modern-winformswpf-mvvm)
4. [Data Access Strategy: Hybrid EF Core + Dapper + Parameterized ADO.NET](#4-data-access-strategy-hybrid-ef-core--dapper--parameterized-adonet)
5. [Strangler Fig Strategy for Legacy VB.NET & .NET Framework 4.x](#5-strangler-fig-strategy-for-legacy-vbnet--net-framework-4x)
6. [Cross-Cutting .NET Solution Governance](#6-cross-cutting-net-solution-governance)
7. [Architecture Anti-Patterns to Reject Early](#7-architecture-anti-patterns-to-reject-early)
8. [ADR Authoring Checklist](#8-adr-authoring-checklist)

---

## 1. Quick Architecture Decision Matrix

| System Context & Constraints | Recommended Pattern | Project Count Target | Primary Trade-Off |
| :--- | :--- | :--- | :--- |
| **CRUD-heavy internal API, Admin Portal, or Line-of-Business feature set** | **Vertical Slice Architecture** (`Features/<Domain>/<CommandOrQuery>.cs`) | 1–2 projects (`App` + `Tests`) | Fast feature velocity and zero pass-through abstraction tax; requires discipline to extract genuinely shared domain invariants. |
| **Complex domain invariants (accounting, payroll, inventory costing, underwriting) with multiple entry points (API + Worker + Desktop)** | **Clean / Onion Architecture** (`Domain`, `Application`, `Infrastructure`, `Presentation`) | 4–5 projects | Protects pure domain logic from ORM/HTTP coupling and enables fast unit tests; overkill if 80% of endpoints are simple pass-through CRUD. |
| **Growing multi-domain enterprise system (Billing, Warehouse, HR, CRM) deployed as one unit** | **Modular Monolith** (`Modules.<BoundedContext>` with strict internal types & explicit contracts) | 1 Host + 1–2 projects per Bounded Context | Strong domain isolation without distributed microservice latency/saga overhead; requires strict prohibition on cross-module table joins. |
| **WinForms Desktop App (`.NET Framework 4.7.2/4.8` or `.NET 8/9/10-windows`, C# or VB.NET)** | **Model-View-Presenter (MVP Passive View / Supervising Controller)** | `Core` (ClassLib) + `WinForms` + `Tests` | Keeps `Form.cs`/`Form.vb` thin, protects Visual Studio Designer files, and makes 100% of presentation rules unit-testable without instantiating HWND handles. |
| **WPF Desktop App or Modern `.NET 8+` WinForms with `IBindableComponent` / Command Binding** | **MVVM (`CommunityToolkit.Mvvm`)** | `Core/ViewModels` + `DesktopUI` + `Tests` | Declarative data/command binding eliminates manual control synchronization; avoid in legacy `.NET Fx` WinForms where two-way `INotifyPropertyChanged` plumbing gets brittle. |
| **High-read reporting dashboards + transactional write workflows** | **Hybrid CQRS-Lite (EF Core Writes + Dapper Reads)** | Shared inside Slice or `Infrastructure` | EF Core guarantees change tracking, concurrency tokens, and migrations on writes; Dapper delivers zero-tracking, index-tuned SQL projections on complex reads. |
| **Legacy 5,000-line VB.NET / `.NET Framework 4.x` monolith undergoing active feature work** | **Strangler Fig + Multi-Targeted Core Library (`net48;net8.0`)** | Existing App + `Shared.Domain` (`netstandard2.0` or `net48;net8.0`) + New Host | Zero "big-bang rewrite" freeze; legacy WinForms/WebForms and modern ASP.NET Core share one compiled business library during transition. |

---

## 2. Clean Architecture vs. Vertical Slice vs. Modular Monolith

### Vertical Slice Reference Layout
Choose Vertical Slice when features evolve independently by **business capability** rather than by horizontal technical tier:

```text
src/Invoicing.Api/
├── Common/                     # Auth, ProblemDetails, DbContext, Dapper connection factory
├── Domain/                     # Shared Entities & Value Objects (Invoice, Money, TaxPolicy)
└── Features/
    ├── CreateInvoice/
    │   ├── CreateInvoiceEndpoint.cs
    │   ├── CreateInvoiceCommand.cs
    │   ├── CreateInvoiceValidator.cs
    │   └── CreateInvoiceHandler.cs
    └── GetOverdueAgingReport/
        ├── GetOverdueAgingEndpoint.cs
        └── GetOverdueAgingQuery.cs     # Uses Dapper projection directly
```

- **Why it excels in Multi-Agent Pods:** Parallel subagents implementing `Features/CreateInvoice` and `Features/IssueCreditNote` edit completely separate directories with minimal merge friction, provided endpoint discovery uses modular `IEndpointGroup` registration rather than a monolithic 900-line `Program.cs`.
- **Guardrail:** Never copy-paste tax calculation or state-transition rules across slices. The second time a domain policy appears, move it onto the rich `Domain/` entity or domain policy class.

### Clean Architecture Reference Layout
Choose Clean Architecture when **the same domain rules drive multiple delivery hosts** (e.g., an ASP.NET Core Web API, a nightly `BackgroundService` billing worker, and an internal WinForms operations console):

```text
src/
├── Ledger.Domain/              # Zero external NuGet refs; Entities, ValueObjects, DomainExceptions
├── Ledger.Application/         # Use-cases, DTOs, Validators, Port Interfaces (ILedgerRepository, IClock)
├── Ledger.Infrastructure/      # EF Core DbContext, Dapper Queries, Outbox, External HTTP Clients
├── Ledger.Api/                 # Minimal API / Controllers, AuthN/AuthZ, OpenAPI, ProblemDetails
└── Ledger.Worker/              # BackgroundService hosts consuming Ledger.Application use-cases
```

- **Guardrail:** Reject generic `IRepository<TEntity>` wrappers that expose `IQueryable<T>` or hide EF Core capabilities. Either define focused aggregate repositories (`IInvoiceRepository.GetWithLinesForUpdateAsync(id, ct)`) or expose a narrow `IApplicationDbContext` interface to `Application` handlers.

### Modular Monolith Boundaries
Default to a **Modular Monolith** over distributed microservices unless independent horizontal scaling, regulatory isolation, or separate team release cadences prove necessary:
- Mark module implementation classes `internal` (or `Friend` in VB.NET) inside `Modules.Warehouse`.
- Expose cross-module communication strictly through `Modules.Warehouse.Contracts` (in-process commands/queries or transactional outbox events).
- Enforce database schema separation (`warehouse.StockItems`, `billing.Invoices`) and ban cross-module SQL joins or cross-module EF Core foreign keys.

---

## 3. Desktop UI Patterns: WinForms MVP vs. Modern WinForms/WPF MVVM

### WinForms Model-View-Presenter (MVP) — Standard for C# & VB.NET WinForms
WinForms `Form` classes inherit from `System.Windows.Forms.Control`, binding UI state to OS window handles (`HWND`), GDI+ resources, and modal `MessageBox.Show` dialogs. Putting business or SQL code inside `btnSave_Click` blocks headless CI testing and risks corrupting `.Designer.cs` / `.Designer.vb`.

```csharp
// Shared or Presentation Contract (100% free of System.Windows.Forms types)
public interface IStockTransferView
{
    int SourceWarehouseId { get; }
    int DestinationWarehouseId { get; }
    IReadOnlyList<TransferLineInput> Lines { get; }
    bool IsBusy { set; }

    event EventHandler? SubmitTransferRequested;

    void ShowValidationErrors(IReadOnlyDictionary<string, string> fieldErrors);
    void NotifyTransferCompleted(string transferNumber);
}
```

- **Thin Form Adapter:** `FrmStockTransfer.cs` / `FrmStockTransfer.vb` implements `IStockTransferView`, raises `SubmitTransferRequested` from `btnSubmit_Click`, toggles `UseWaitCursor` / button enabled state inside `IsBusy`, and keeps `InitializeComponent()` pure for Visual Studio Designer.
- **Async Presenter Discipline:** Instead of `event EventHandler` calling `async void` logic blindly, have the Presenter expose `public async Task OnSubmitAsync(CancellationToken ct)` called from a thin top-level `async void btnSubmit_Click` / `Async Sub btnSubmit_Click` wrapped in a structured try/catch error handler.

### MVVM (`CommunityToolkit.Mvvm`) — Standard for WPF & Modern .NET 8+ Data-Bound Desktop
- In C# (`net8.0-windows+`), leverage source-generated `[ObservableProperty]` and `[RelayCommand(IncludeCancelCommand = true)]` so long-running commands automatically expose an `ICommand` cancel hook.
- In VB.NET WPF/WinForms projects (where Roslyn C# source generators do not run), inherit `ObservableObject` explicitly and call `SetProperty( _backingField, value )` with `AsyncRelayCommand(AddressOf LoadAsync)`.
- Keep `System.Windows` (`Window`, `Visibility`, `Brush`) out of ViewModels; convert booleans and state enums in XAML via `IValueConverter` or DataTriggers.

---

## 4. Data Access Strategy: Hybrid EF Core + Dapper + Parameterized ADO.NET

| Workload Type | Optimal Tool | Mandatory Engineering Rules |
| :--- | :--- | :--- |
| **Aggregate Writes, State Transitions, Schema Migrations** | **EF Core** (`DbContext`) | Keep `DbContext` short-lived per request. In WinForms, WPF, or Blazor Server, inject `IDbContextFactory<AppDbContext>` and create/dispose a fresh context per user operation! |
| **Read-Heavy Grids, Dashboards, Paged Search, Complex Joins** | **Dapper** (or EF Core `.AsNoTracking().Select(...)`) | Project directly to immutable DTOs (`SELECT col1, col2...`, never `SELECT *`). Always wrap SQL + parameters in `new CommandDefinition(sql, param, cancellationToken: ct)`. |
| **Legacy `.NET Framework` / VB.NET WinForms Modules** | **Parameterized ADO.NET** (`SqlConnection`, `SqlCommand`) | Wrap `SqlConnection`, `SqlCommand`, and `SqlDataReader` in `Using` blocks. Specify explicit `SqlDbType` and length (`cmd.Parameters.Add("@Code", SqlDbType.VarChar, 32).Value = code`) to avoid `AddWithValue` implicit conversion scans. |

---

## 5. Strangler Fig Strategy for Legacy VB.NET & .NET Framework 4.x

When evolving an operational VB.NET or C# `.NET Framework 4.x` application without freezing business delivery:

1. **Audit Baseline Health:** Run `vbnet-csharp-modernizer/scripts/Test-VbNetStrictCompliance.ps1` and `Inspect-DotNetSolution.ps1` to identify `Option Strict Off` files, `packages.config`, COM interop dependencies, and Designer form counts.
2. **Introduce a Multi-Targeted Bridge Library:**
   - Create an SDK-style class library targeting `<TargetFrameworks>net48;net8.0</TargetFrameworks>` (or `netstandard2.0` when consumed by both `.NET Framework 4.7.2+` and `.NET 8/9/10`).
   - Mark the bridge assembly `<Assembly: CLSCompliant(True)>` so public methods avoid case-only overload collisions or C#-only `init`/`ref struct` types that break VB.NET callers.
3. **Peel the God Form Inside-Out:**
   - **Step 1:** Extract pure domain calculations (pricing, discounts, tax, validation) into strict unit-tested classes in the bridge library.
   - **Step 2:** Extract inline `SqlCommand` / `SqlDataAdapter` code from `Form1.vb` into parameterized repository classes.
   - **Step 3:** Introduce an `IView` + MVP Presenter seam so new features and ASP.NET Core APIs reuse the exact same application services as the legacy WinForms desktop client.
4. **Upgrade Leaf-to-Root:** Migrate leaf libraries to SDK-style project files first, then background services/web APIs to `.NET 8/10`, and finally desktop hosts to `net8.0-windows` once 3rd-party WinForms controls and COM components are verified.

---

## 6. Cross-Cutting .NET Solution Governance

- **Centralized Build Configuration:** Place shared settings (`LangVersion`, `Nullable`, `OptionStrict`, `Deterministic`, `AnalysisLevel`) in root `Directory.Build.props`, and pin NuGet versions centrally in `Directory.Packages.props`.
- **RFC 9457 `ProblemDetails` Everywhere:** Standardize HTTP API errors on `ProblemDetails` / `ValidationProblemDetails` with correlation trace IDs (`Activity.Current?.Id ?? HttpContext.TraceIdentifier`) rather than leaking raw exception stack traces.
- **Deterministic Time & Concurrency:** Depend on `TimeProvider` rather than static `DateTime.Now`, and configure `RowVersion` / `xmin` optimistic concurrency tokens on mutable financial or inventory aggregates.
- **Resilient Outbound I/O:** Register typed `HttpClient` services via `IHttpClientFactory` + `Microsoft.Extensions.Http.Resilience` (`AddStandardResilienceHandler`)—never `new HttpClient()` per call (socket exhaustion) or static `HttpClient` without `PooledConnectionLifetime` (stale DNS).

---

## 7. Architecture Anti-Patterns to Reject Early

1. **Singleton or Form-Scoped `DbContext`:** Keeping one `DbContext` alive for the lifetime of a WinForms Form causes stale cache reads, memory bloat, and unrecoverable state after a single failed `SaveChangesAsync`. Always use `IDbContextFactory<T>`.
2. **Startup `Database.Migrate()` in Multi-Replica Hosts:** Triggers concurrent migration locks and blocks blue/green rollbacks. Use EF Core Migration Bundles (`efbundle.exe`) or idempotent SQL scripts in CI/CD before traffic cutover.
3. **Sync-Over-Async Bridges (`.Result`, `.Wait()`, `.GetAwaiter().GetResult()`):** Guaranteed deadlock vector on WinForms/WPF `SynchronizationContext` and ASP.NET Framework `AspNetSynchronizationContext`, and causes thread-pool starvation in ASP.NET Core.
4. **Exposing Persistence Entities Over Wire or UI Contracts:** Leaks internal schema changes, causes JSON cycle crashes, and opens mass-assignment security flaws. Map explicitly to DTOs defined in `_shared/blackboard/03-contracts.md`.

---

## 8. ADR Authoring Checklist

Whenever choosing a solution structure, introducing a new NuGet architectural dependency, or changing data/auth boundaries, draft an ADR using `../assets/adr-template.md` and verify:
- [ ] At least two viable alternatives were compared against concrete workspace constraints (TFM, team language mix, deployment target).
- [ ] Cross-language (`C#` <-> `VB.NET`) and `.NET Framework` <-> Modern `.NET` compatibility impacts are explicitly stated.
- [ ] Verification gates (build tool, test strategy, security review) are defined upfront.
