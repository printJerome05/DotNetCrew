# .NET System Handbook, Onboarding & Runbook Templates

## 1. `ARCHITECTURE.md` Essential Sections
1. **System Purpose & Scope** — Business domain, user personas, SLAs.
2. **Solution & Project Inventory** — Table of every `.csproj`/`.vbproj`, language, TFM, kind, and owner.
3. **Architecture & Data-Flow Diagrams** — Embedded Mermaid C4 Context, Dependency Graph, Sequence Diagram, and ERD.
4. **API & UI Catalog** — Controllers/Minimal APIs, WinForms Forms, WPF Windows, Blazor/Razor views.
5. **Data Layer & Transactions** — `DbContext` models, Dapper/ADO.NET read paths, concurrency strategy, migration policy.
6. **Configuration & Secrets Contract** — Config key names only (never values), required environment variables, Key Vault/DPAPI usage.
7. **Known Constraints & Tech Debt** — Legacy COM/32-bit dependencies, `.NET Fx 4.x` islands, planned Strangler Fig seams.

## 2. `ONBOARDING.md` (First-Hour Developer Guide)
- Exact prerequisites (`.NET SDK` version, Visual Studio workloads for WinForms/VB.NET, SQL Server/Docker).
- Exact build command (`dotnet build` vs `MSBuild.exe`) and test command (`dotnet test` vs `vstest.console.exe`).
- Local secrets setup (`dotnet user-secrets`) without committing credentials.
- Where to find key entry points (`Program.cs`/`Program.vb`, `MainForm`, `DbContext`, CI workflows).

## 3. Support & Operations Runbook
- Health endpoints (`/health/live`, `/health/ready`) and log locations.
- Top 5 failure modes (e.g., DB timeout, IIS `500.30`, ClickOnce signature mismatch, Crystal 75-job limit) and exact triage commands.
- Link to `deployment-infra-agent` rollout & 5-minute rollback procedures.
