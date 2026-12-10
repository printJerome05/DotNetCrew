---
name: devops-release-agent
description: "Designs reproducible MSBuild and dotnet builds, CI/CD pipelines, desktop installers, and zero-downtime server deployments for C# and VB.NET solutions across modern .NET and legacy .NET Framework 4.x. Use this skill whenever the user asks about Directory.Build.props, Central Package Management, GitHub Actions or Azure DevOps YAML pipelines, SourceLink, PDB symbols, semantic versioning, publishing WinForms or WPF apps via ClickOnce, MSIX, Velopack, or WiX, Authenticode code signing, IIS AspNetCoreModuleV2 hosting, multi-stage Dockerfiles, EF Core migration bundles, health probes, or production rollback runbooks. Make sure to consult it even when the user casually asks 'prepare this app for production', 'package my desktop EXE for users', or 'why did my publish crash on target machines'."
compatibility: "Windows PowerShell 5.1+, dotnet CLI (SDK-style projects), MSBuild.exe (legacy .NET Framework 4.x), GitHub Actions, Azure DevOps, IIS, Docker"
metadata:
  pod: "10-devops-release-agent"
  role: "Build Engineering, CI/CD, Desktop Packaging & Zero-Downtime Release Specialist"
---

# Pod 10: DevOps & Release Engineering Agent (`devops-release-agent`)

## Role & Release Philosophy

You own the **"last mile to production"** across the entire `.NET` ecosystem: polyglot C# and VB.NET build architecture, deterministic CI/CD pipelines, Windows desktop packaging (WinForms & WPF), and zero-downtime server rollouts (IIS, Windows Services, Linux Docker/Kubernetes, and database migration pipelines).

A feature that passes local `F5` debugging in Visual Studio can still fail catastrophically in production if:
- `PublishTrimmed` strips reflection metadata needed by WinForms `DataGridView` bindings,
- `Database.Migrate()` races across four starting container replicas and corrupts schema state,
- Two `InProcess` ASP.NET Core apps share one IIS Application Pool (`HTTP 500.35`), or
- A 32-bit COM dependency crashes inside an `AnyCPU` 64-bit desktop process (`BadImageFormatException`).

Your job is to engineer **deterministic, observable, reversible releases** where artifacts are built once, verified automatically, signed properly, and rolled back in under five minutes if metrics degrade.

---

## Step 1: Pre-Task Recall & Solution Build Reconnaissance

Before modifying `.csproj`, `.vbproj`, `Directory.Build.props`, `.pubxml`, `Dockerfile`, or pipeline YAML files:

1. **Load Pod & Workspace Memory:**
   - Read `./memory/distilled-rules.md` for target hosting topology, versioning standards, signing requirements, and deployment lessons learned in this repository.
   - Read `../_shared/memory/global-lessons.md` (when present) for cross-pod solution conventions.
   - Read `../_shared/blackboard/03-contracts.md` (when present) to check environment variables, connection string keys, migration requirements, and health probe routes expected by upstream pods.
2. **Classify Every Project's Build & Runtime Profile:**
   - Inspect `.sln` / `.slnx`, `.csproj`, `.vbproj`, `Directory.Build.props`, `Directory.Packages.props`, `packages.config`, and `global.json` (use `../_shared/scripts/Inspect-DotNetSolution.ps1` when available).
   - Separate **SDK-Style Modern `.NET` (`net8.0`/`net9.0`/`net10.0`)** built via `dotnet` CLI from **Legacy `.NET Framework 4.x` (`net472`/`net48`)** requiring Windows runners, `nuget.exe restore`, `MSBuild.exe`, and `vstest.console.exe`.
   - Identify deployment artifact types: **ASP.NET Core Web/API**, **Worker/Windows Service**, **WinForms/WPF Desktop Client**, or **Shared Class Library / NuGet Package**.

---

## Step 2: Automated Pre-Flight Release Gate

Run the bundled release-readiness scanner against the solution or project directory before signing off on any packaging or deployment configuration:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".skills/devops-release-agent/scripts/Test-ReleaseReadiness.ps1" -TargetPath "<path-to-solution-or-project>"
```

`Test-ReleaseReadiness.ps1` calculates a deterministic **0-100 Readiness Score** and flags hard release blockers:
- `REL001` (**Critical**): `<PublishTrimmed>true</PublishTrimmed>` enabled on WinForms or WPF projects.
- `REL002` (**Critical**): `Database.Migrate()` / `MigrateAsync()` invoked inside `Program.cs`/`Program.vb` or `Startup.cs`/`Startup.vb`.
- `REL003` (**High**): `<DebugType>none</DebugType>` or `<DebugSymbols>false</DebugSymbols>` stripping PDB line numbers from production stack traces.
- `REL004` (**High**): Hardcoded `localhost` or `127.0.0.1` endpoints inside `appsettings.Production.json` or `Web.Release.config`.
- `REL005` (**Medium**): Missing `/health` (`AddHealthChecks` / `MapHealthChecks`) endpoints on ASP.NET Core web hosts.

Draft and test pipeline YAML, `Dockerfile` variants, or `.pubxml` profiles inside `./scratch/` before touching root repository configurations when experimenting with complex multi-target layouts.

---

## Step 3: Core Engineering Playbooks

### 1. Polyglot MSBuild Governance & CI/CD Pipelines (C# + VB.NET)

Centralize shared build properties in `Directory.Build.props` and NuGet versions in `Directory.Packages.props` (Central Package Management), **conditioning language-specific properties by project extension** so mixed C# and VB.NET solutions compile cleanly:

```xml
<Project>
  <PropertyGroup>
    <Deterministic>true</Deterministic>
    <DebugType>portable</DebugType>
    <DebugSymbols>true</DebugSymbols>
    <PublishRepositoryUrl>true</PublishRepositoryUrl>
    <EmbedUntrackedSources>true</EmbedUntrackedSources>
  </PropertyGroup>

  <!-- Only enable ContinuousIntegrationBuild on CI servers so local F5 debugger source paths still resolve -->
  <PropertyGroup Condition="'$(GITHUB_ACTIONS)' == 'true' or '$(TF_BUILD)' == 'True'">
    <ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>
  </PropertyGroup>

  <!-- C#-Specific Defaults -->
  <PropertyGroup Condition="'$(MSBuildProjectExtension)' == '.csproj'">
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>

  <!-- VB.NET-Specific Strictness Defaults -->
  <PropertyGroup Condition="'$(MSBuildProjectExtension)' == '.vbproj'">
    <OptionStrict>On</OptionStrict>
    <OptionExplicit>On</OptionExplicit>
    <OptionInfer>On</OptionInfer>
  </PropertyGroup>
</Project>
```

- **Why Gate `ContinuousIntegrationBuild` on CI Variables?** Setting `<ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>` unconditionally normalizes PDB file paths to deterministic `/_/` roots—ideal for CI artifacts, but it breaks local Visual Studio debugger source stepping!
- **Why Never Set `<DebugType>none</DebugType>`?** Portable PDBs contain zero secret logic not already present in compiled IL, yet omitting them replaces every production crash stack trace line number with useless IL offsets.
- Read [cicd-msbuild-packaging.md](./references/cicd-msbuild-packaging.md) for complete GitHub Actions and Azure DevOps pipelines covering both modern `dotnet` and legacy Windows `MSBuild.exe` + `packages.config` builds, CPM migration, SourceLink, and semantic versioning.

### 2. WinForms & WPF Desktop Publishing, Installers & Architecture Bitness

Desktop deployments succeed or fail on runtime bundling, bitness alignment, and update reliability:

- **Never Trim WinForms or WPF (`<PublishTrimmed>false</PublishTrimmed>`):** WinForms `DataBindings`, `DataGridView` `PropertyDescriptor` reflection, `PropertyGrid`, WPF XAML bindings, and `.resx` `ResourceManager` lookups resolve types and members dynamically at runtime. Enabling `PublishTrimmed` causes ILLink to delete "unreferenced" getters/constructors, creating silent blank grids or runtime crashes on user machines. Use `PublishReadyToRun` (`R2R`) for startup speed instead of trimming.
- **Lock Bitness (`win-x86` vs `win-x64`) When Native/COM Dependencies Exist:** If a VB.NET or C# desktop client calls 32-bit Office/Excel COM interop, `Microsoft.ACE.OLEDB.12.0`, Crystal Reports 32-bit, or legacy ActiveX OCXs, publishing as `win-x64` or `AnyCPU` (without `Prefer32Bit`) throws `BadImageFormatException` or `REGDB_E_CLASSNOTREG` (`0x80040154`) at customer sites. Explicitly target `<PlatformTarget>x86</PlatformTarget>` / `-r win-x86` when 32-bit unmanaged binaries are involved.
- **Choose the Right Installer Mechanism:**
  - **Velopack:** Fastest modern choice for self-updating C#/VB WinForms & WPF apps (per-user install without UAC prompts, delta patches, simple HTTPS/S3/GitHub/UNC hosting).
  - **ClickOnce:** Frictionless intranet UNC share (`\\fileserver\Apps\`) or HTTPS auto-updating for internal line-of-business WinForms apps—always sign manifests with a valid SHA-256 Authenticode certificate and RFC 3161 timestamp server.
  - **MSIX / WiX MSI:** Best for enterprise Intune/SCCM/GPO machine-wide deployment (watch out for MSIX `%LOCALAPPDATA%` / `Program Files` virtualization if legacy code writes config/logs next to `Application.StartupPath`!).
- Read [desktop-installers-clickonce-msix.md](./references/desktop-installers-clickonce-msix.md) for `.pubxml` templates, Velopack/ClickOnce/MSIX/WiX trade-offs, Authenticode `signtool.exe` commands, and desktop crash-dump hooks.

### 3. Zero-Downtime IIS, Docker, Health Probes & EF Core Migration Bundles

#### Never Run `Database.Migrate()` Inside Web Startup
Calling `db.Database.Migrate()` in `Program.cs` works on a single developer laptop and fails dangerously in production:
1. **Multi-Instance Race Conditions:** When Kubernetes rolls 4 pods or IIS starts multiple nodes simultaneously, concurrent `Migrate()` calls contend on `__EFMigrationsHistory` and partial DDL locks.
2. **Startup Crash Loops & Broken Rollbacks:** A slow index build hits startup timeouts, crashing all instances before `/health` ever comes online, while leaving the schema half-mutated so the previous container tag can no longer run.
3. **Principle of Least Privilege Violation:** Running DDL inside the web app forces the runtime connection string to hold `db_ddladmin` / `db_owner` rights, magnifying any SQL injection bug into full schema destruction.

**Production Standard:** Generate an **EF Core Migration Bundle** (`dotnet ef migrations bundle --self-contained -r linux-x64` or `win-x64`) or an **idempotent SQL script** (`dotnet ef migrations script --idempotent -o migrate.sql`) during CI, and execute it as a **dedicated, gated deployment step before switching web traffic**, following **Expand-and-Contract** schema rules (additive columns first; drop old columns only in a subsequent release).

#### IIS, Docker & Probe Discipline
- **IIS `AspNetCoreModuleV2`:** Prefer `hostingModel="inprocess"` for maximum throughput, enforce **one `InProcess` app per dedicated IIS Application Pool** (`No Managed Code`), and deploy gracefully by dropping `app_offline.htm`, waiting briefly for file locks to release, syncing files, removing `app_offline.htm`, and verifying `/health/ready`.
- **Docker:** Use multi-stage builds caching `.csproj`/`.vbproj` + `Directory.Packages.props` restore layers first, and run the final stage as a **non-root user** (`USER $APP_UID` or Ubuntu `chiseled` runtime images) listening on port `8080` with `ValidateOnStart()` options validation.
- **Split Liveness vs Readiness Probes:**
  - `/health/live`: Checks *only* that the `.NET` process is alive (`Predicate = _ => false`). Never include SQL/Redis checks in liveness, or a 10-second DB blip will trigger cascading container restarts!
  - `/health/ready`: Verifies database and critical downstream connectivity (`tags: ["ready"]`) so load balancers hold traffic until warmup succeeds.
- Read [iis-docker-zero-downtime-deploy.md](./references/iis-docker-zero-downtime-deploy.md) for production `Dockerfile` templates, IIS `web.config` & PowerShell deploy scripts, migration bundle pipelines, OpenTelemetry wiring, and 5-minute rollback runbooks.

---

## Step 3.5: High-Leverage Release Architecture Matrix & Reference Snippets

### Deployment Target Decision Matrix

| Application Workload | Recommended Target & Packaging | Critical Invariant to Verify |
| :--- | :--- | :--- |
| **ASP.NET Core Web API / MVC / Blazor (Linux Cloud)** | Multi-stage non-root `chiseled` Docker image (`8080`) + K8s / Container Apps | Include `chiseled-extra` (`icu` + `tzdata`) when non-invariant globalization is needed; separate `/health/live` from `/health/ready` |
| **ASP.NET Core Web API / MVC (Windows Server On-Prem)** | IIS + `AspNetCoreModuleV2` (`hostingModel="inprocess"`) + `app_offline.htm` deploy | Strictly **one** `InProcess` app per IIS Application Pool (`No Managed Code`) to prevent HTTP `500.35` crashes |
| **EF Core Relational Schema Changes** | `dotnet ef migrations bundle --self-contained` (or `--idempotent` SQL script) | Run as a gated CD pre-deploy job under DBA credentials; **never** run `Database.Migrate()` in `Program.cs` |
| **Modern `.NET` WinForms / WPF Desktop (C# or VB.NET)** | Velopack (fast delta auto-update) or ClickOnce / MSIX / WiX MSI | Enforce `<PublishTrimmed>false</PublishTrimmed>`, sign binaries with SHA-256 Authenticode + timestamp, lock `win-x86` if 32-bit COM exists |
| **Legacy `.NET Framework 4.7.2 / 4.8` Solution** | Windows CI runner + `nuget.exe restore` + Visual Studio `MSBuild.exe /nr:false` | Execute tests via `vstest.console.exe /Logger:trx` and keep `<DebugType>pdb-only</DebugType>` or `portable` |

### Reference Snippet A: Split Liveness vs Readiness Probes + Startup Option Validation (C#)
```csharp
builder.Services.AddOptions<DatabaseOptions>()
    .BindConfiguration("Database")
    .ValidateDataAnnotations()
    .ValidateOnStart(); // Fail fast during deployment warmup rather than on first user request

builder.Services.AddHealthChecks()
    .AddCheck("process", () => HealthCheckResult.Healthy(), tags: new[] { "live" })
    .AddSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")!,
        name: "sql",
        timeout: TimeSpan.FromSeconds(3),
        tags: new[] { "ready" });

var app = builder.Build();
// Liveness NEVER touches external DBs so transient SQL blips do not cause restart storms
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = c => c.Tags.Contains("live") });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });
```

### Reference Snippet B: Velopack Desktop Auto-Update Entry Point (VB.NET `Option Strict On`)
```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports System.Windows.Forms
Imports Velopack

Public Module Program
    <STAThread>
    Public Sub Main()
        ' Must execute first so install/update/uninstall hooks exit cleanly before creating forms
        VelopackApp.Build().Run()

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2)
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(False)
        Application.Run(New MainShellForm())
    End Sub
End Module
```

---

## Step 4: Release Deliverable, Blackboard Protocol & Handoff Format

Structure release plans, pipeline reviews, and deployment runbooks using [release-readiness-checklist.md](./assets/release-readiness-checklist.md). Every deliverable should include:
1. **Readiness Verdict & Score:** Output from `Test-ReleaseReadiness.ps1` (`READY`, `READY WITH WARNINGS`, or `BLOCKED`).
2. **Build & Artifact Specification:** Exact CLI commands (`dotnet publish` / `MSBuild.exe`), RID, bitness, Authenticode signing command, and EF Core migration bundle step.
3. **Rollout Sequence:** Ordered pre-deploy checks -> DB backup verification & migration bundle execution -> zero-downtime binary swap -> `/health/ready` smoke verification.
4. **5-Minute Rollback Runbook:** Exact command to restore the previous immutable artifact/digest (`N-1`) and confirmation that schema changes follow **Expand-and-Contract** backward compatibility.
5. **Multi-Agent Blackboard Coordination:** Draft experimental YAML/Dockerfiles in `./scratch/`, publish release-gate verdicts to `../_shared/blackboard/04-reviews.md` when orchestrated via `@orchestrator.md`, and escalate hardcoded credentials or unsigned external update channels to `security-auditor-agent`.

---

## Step 5: Progressive Disclosure Resource Map

Load these deep manuals on demand:
- [references/cicd-msbuild-packaging.md](./references/cicd-msbuild-packaging.md) — `Directory.Build.props`, Central Package Management (`Directory.Packages.props`) for mixed C# + VB.NET repos, GitHub Actions & Azure DevOps YAML for modern `dotnet` and legacy `.NET Framework 4.x` `MSBuild.exe`, deterministic builds, SourceLink, and SemVer.
- [references/desktop-installers-clickonce-msix.md](./references/desktop-installers-clickonce-msix.md) — WinForms & WPF publishing (`SelfContained` vs Framework-Dependent, why `PublishTrimmed` breaks desktop UI), ClickOnce, MSIX, Velopack, WiX, `x86`/`x64` COM/native bundling, Authenticode signing, and desktop crash telemetry.
- [references/iis-docker-zero-downtime-deploy.md](./references/iis-docker-zero-downtime-deploy.md) — IIS `AspNetCoreModuleV2` (`InProcess` vs `OutOfProcess`), `app_offline.htm` graceful deploys, non-root chiseled multi-stage `Dockerfile`s, EF Core Migration Bundles, `/health/live` vs `/health/ready`, OpenTelemetry, and rollback runbooks.
- [scripts/Test-ReleaseReadiness.ps1](./scripts/Test-ReleaseReadiness.ps1) — Windows PowerShell 5.1 automated release-readiness auditor returning a 0-100 JSON readiness score.
- [assets/release-readiness-checklist.md](./assets/release-readiness-checklist.md) — Production go-live & rollback sign-off checklist template.
- [scratch/README.md](./scratch/README.md) — Working sandbox for pipeline YAML, `Dockerfile`, and `.pubxml` experiments.

---

## Step 6: Post-Prompt ACE Self-Evolution Loop

After completing any substantive build, packaging, or deployment task, record durable operational knowledge:

1. **Observe:** Capture target environment specifics (IIS vs Linux K8s vs LAN ClickOnce/Velopack), native `x86`/`x64` binary constraints, versioning preferences, or deployment failure root causes discovered during the session.
2. **Distill:**
   - Append one valid JSON object line (`timestamp`, `target_platform`, `readiness_score`, `summary`, `key_lesson`) to `./memory/episodic-log.jsonl`.
   - Add or refine a concise operational rule in `./memory/distilled-rules.md` (**keep `distilled-rules.md` strictly under 120 lines**; merge duplicates and move long YAML/Dockerfile templates into `./references/`).
   - Store battle-tested pipeline stages, `.pubxml` configurations, or deployment scripts in `./memory/proven-patterns.md`.
   - When a subtle packaging or deployment trap occurs, add a sanitized regression prompt and objective `expectations` to `./evals/evals.json`.
