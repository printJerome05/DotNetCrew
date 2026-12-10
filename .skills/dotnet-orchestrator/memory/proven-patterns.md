# Proven Architectural & Orchestration Patterns (`dotnet-orchestrator`)

Reusable multi-project blueprints validated across C# and VB.NET solutions.

---

## Pattern 1: Polyglot Multi-Targeted Contract Bridge (`net48;net8.0`)
**Context:** An existing `.NET Framework 4.8` VB.NET WinForms desktop client and a new `.NET 8+` C# ASP.NET Core Web API must share domain DTOs, validation rules, and calculation logic without duplicating code.

**Structure:**
1. Create `Shared.Contracts` as an SDK-style C# or VB.NET class library with `<TargetFrameworks>net48;net8.0</TargetFrameworks>` and `[assembly: CLSCompliant(true)]`.
2. Avoid `init` properties (`IsExternalInit`) on public DTOs consumed by VB.NET; use standard `{ get; set; }` properties or primary/explicit constructors with `get`-only properties.
3. Reference `Shared.Contracts` from both the legacy `.vbproj` (upgraded to `PackageReference` or SDK-style `net48-windows`) and the modern `net8.0` Web API project.

---

## Pattern 2: 4-Wave Blackboard Feature Topology
**Context:** Delivering a feature spanning SQL Server, ASP.NET Core API, Razor/Blazor Web UI, and WinForms Desktop without merge conflicts.

**Waves:**
- **Wave 0 (`dotnet-orchestrator`, serial):** Fingerprint repo -> write `01-goal.md`, `02-plan.md`, `03-contracts.md` -> scaffold shared DTOs.
- **Wave 1 (`data-persistence-agent`, serial):** Add entity configurations, concurrency `RowVersion`, EF migration, and Dapper read query.
- **Wave 2 (`backend-dotnet-agent` + `winforms-desktop-agent` + `web-frontend-agent`, parallel `workspace="share"`):** Build disjoint presentation/API projects against frozen `03-contracts.md`.
- **Wave 3 (`qa-testing-agent` + `security-auditor-agent`, parallel):** Run integration/Presenter tests concurrently with a strict read-only OWASP diff audit.

---

## Pattern 3: Expand-Contract Zero-Downtime SQL Evolution
**Context:** Modifying a live SQL Server table shared between a rolling IIS/Docker API deployment and LAN-deployed WinForms desktop clients.

**Steps:**
1. **Expand:** Add new nullable column (or defaulted column) + dual-write trigger/application logic; old WinForms clients continue functioning without `SqlException`.
2. **Backfill:** Migrate historical rows in small batched transactions (`TOP (5000)`) to avoid transaction log bloat and lock escalation.
3. **Contract:** Switch all readers to the new column once 100% of desktop/web clients are upgraded; drop legacy column in a subsequent release.
