# Distilled Architectural & Orchestration Rules (`dotnet-orchestrator`)

Curated high-signal rules loaded on every `dotnet-orchestrator` activation. Keep strictly crisp (`<= 120 lines`).

1. **Fingerprint Before Planning:** Always inspect `solution-profile.json` or run `Inspect-DotNetSolution.ps1` first so legacy `.NET Framework 4.x` (`MSBuild.exe`) and modern SDK (`.NET 8/9/10`, `dotnet` CLI) projects are never conflated.
2. **Lock Contracts Before Fan-Out:** Freeze SQL column types, DTO shapes, HTTP `ProblemDetails` status codes, and WinForms `IView` interfaces in `_shared/blackboard/03-contracts.md` before launching parallel implementation pods.
3. **Slice Vertically, Never Horizontally:** Deliver thin end-to-end tracer bullets (Schema -> Persistence -> API/Presenter -> UI -> Test) so serialization, auth, and nullability mismatches surface immediately.
4. **Co-Load VB.NET Specialist on Every `.vb` Touch:** Whenever a task touches `.vb` or `.vbproj` files alongside UI, API, or SQL work, co-assign `vbnet-csharp-modernizer` to preserve `Option Strict On` and VB semantics.
5. **Enforce `CLSCompliant` Polyglot Seams:** Keep public contracts shared between C# and VB.NET free of case-only identifier collisions, unsigned integer public APIs, `ref struct`, or C# `init` setters that break older VB compilers.
6. **Serialize Shared File Edits:** Modify `.sln`, `Directory.Build.props`, `Directory.Packages.props`, `Program.cs`, and `AppDbContext` in a single serial wave before parallelizing across disjoint folders with `workspace="share"`.
7. **Diagnose Root Cause Before Patching Bugs:** Route crashes, UI freezes, and deadlocks to `debugger-diagnostics-agent` first to produce a failing reproduction check before any builder pod edits production code.
8. **Choose WinForms MVP Over Code-Behind:** Default C# and VB.NET WinForms features to Passive-View MVP so business/presentation logic is 100% unit-testable headlessly and `InitializeComponent()` stays untouched.
9. **Use `IDbContextFactory` in Stateful Hosts:** Never inject a long-lived `DbContext` into a WinForms `Form`, WPF `Window`, or Blazor Server circuit; scope each unit-of-work via `IDbContextFactory`.
10. **Pair EF Core Writes with Dapper/Projected Reads:** Use EF Core for transactional aggregate writes, concurrency tokens (`RowVersion`), and migrations; use Dapper or `AsNoTracking` DTO projections for read-heavy grids and reports.
11. **Ban Startup `Database.Migrate()` on Web Farms:** Require idempotent SQL scripts or EF Core Migration Bundles in CI/CD rather than running schema migrations inside multi-replica `Program.cs` startup.
12. **Propagate `CancellationToken` End-to-End:** Require every async HTTP endpoint, background worker, and cancellable UI command to pass `CancellationToken` down to EF Core, Dapper `CommandDefinition`, and `HttpClient`.
13. **Enforce Independent Read-Only Security Review:** Always run `security-auditor-agent` in strict read-only mode after code mutations; code-authoring pods never self-certify OWASP compliance.
14. **Prefer Strangler Fig Over Big-Bang Rewrites:** Modernize legacy `.NET Framework` monoliths incrementally using multi-targeted (`net48;net8.0`) class libraries while keeping the host shippable after every seam.
15. **Keep Scratch Artifacts Out of Source Trees:** Confine all dependency DAGs, trade-off tables, and workflow drafts strictly inside `.skills/dotnet-orchestrator/scratch/`.
