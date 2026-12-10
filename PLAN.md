# Master Architecture & Build Plan: Self-Evolving `.NET` Skill-Agent Pods in `.skills/`

> [!IMPORTANT]
> **Core Architectural Shift ("Skills ARE the Agents, Growing on Every Prompt"):**
> Every specialist role lives inside a single unified root—**`.skills/`**—as a **Self-Contained, Self-Evolving Skill-Agent Pod**. Instead of separating static agents from skills, each `.skills/<pod-name>/` directory encapsulates its **Agent Persona + Procedural Playbook (`SKILL.md`)**, **Deep Reference Library (`references/`)**, **Deterministic Validators (`scripts/`)**, **Isolated Sandbox (`scratch/`)**, **Domain Test Harness (`testing/` + `evals/`)**, and **Continual-Learning Memory (`memory/`)**.
>
> You invoke the entire team effortlessly in any prompt via **[orchestrator.md](file:///c:/Users/Jerome/Documents/C%23%20Agents/orchestrator.md)** (e.g., *"Update this invoicing system and add an ASP.NET Core API using `@orchestrator.md`"*), while `.agents/skills.json` also enables native automatic skill discovery across your workspace.

---

## 1. End-to-End Architecture & Routing Topology

```mermaid
flowchart TD
    PROMPT["User Prompt + @orchestrator.md"] --> ROUTER["orchestrator.md (Dynamic Dispatcher & Mission Control)"]
    ROUTER --> RECON["Inspect-DotNetSolution.ps1 (.sln, .csproj, .vbproj, TFM, SDK vs .NET Fx)"]
    RECON --> BOARD[".skills/_shared/blackboard/ (01-goal, 02-plan, 03-contracts, 04-reviews)"]

    BOARD --> PODS["Unified Self-Contained Pods in .skills/"]
    PODS --> P1["dotnet-orchestrator (Architecture, ADRs & Slicing)"]
    PODS --> P2["vbnet-csharp-modernizer (VB.NET, Option Strict, .NET Fx, Interop)"]
    PODS --> P3["backend-dotnet-agent (Web API, Minimal API, MVC, Console, Workers)"]
    PODS --> P4["winforms-desktop-agent (WinForms C#/VB, WPF, Designer, MVP/MVVM, DPI)"]
    PODS --> P5["web-frontend-agent (Razor, Blazor, CSS/Tailwind, TS/SPA + UI Scratch)"]
    PODS --> P6["data-persistence-agent (EF Core, Dapper, ADO.NET/DataSets, SQL)"]

    P2 --> GATE["Adversarial Verification Pods"]
    P3 --> GATE
    P4 --> GATE
    P5 --> GATE
    P6 --> GATE

    GATE --> P7["debugger-diagnostics-agent (Deadlocks, Leaks, Stack Traces, Repros)"]
    GATE --> P8["qa-testing-agent (xUnit, NUnit, MSTest, Playwright, TDD)"]
    GATE --> P9["security-auditor-agent (Strict Read-Only OWASP, SQLi, Secrets, CVEs)"]
    GATE --> P10["devops-release-agent (MSBuild, CI/CD, IIS/Docker, ClickOnce/MSIX)"]

    P8 --> ACE["Post-Prompt ACE Self-Evolution Loop"]
    P9 --> ACE
    P10 --> ACE
    ACE --> MEM["Each Pod's memory/ + evals/ (Distill Rules, Promote Patterns, Compact)"]
```

---

## 2. Complete Workspace & `.skills/` Directory Blueprint

Everything resides cleanly inside `.skills/`, bridged to Antigravity's native skill loader via `.agents/skills.json` and controlled on demand via root `orchestrator.md`:

```text
c:\Users\Jerome\Documents\C# Agents\
├── orchestrator.md                             # [CREATED] Single @orchestrator.md entry point & automatic pod dispatcher
├── PLAN.md                                     # [THIS FILE] Master specification for skill-creator
├── AGENTS.md                                   # Lightweight always-on .NET (C# & VB.NET) golden invariants (< 5 KB)
├── .agents/
│   └── skills.json                             # Points {"entries": [{"path": ".skills"}]} for auto-discovery
└── .skills/
    ├── skill-creator/                          # [EXISTING] Skill factory, eval runner, viewer & description optimizer
    │
    ├── _shared/                                # Cross-team infrastructure shared by all 10 pods
    │   ├── blackboard/                         # Live multi-agent handoff state (kept clean per task)
    │   │   ├── 01-goal.md
    │   │   ├── 02-plan.md
    │   │   ├── 03-contracts.md
    │   │   └── 04-reviews.md
    │   ├── memory/
    │   │   ├── solution-profile.json           # Cached TFM / language / framework map of active repo
    │   │   └── global-lessons.md               # Cross-cutting architectural preferences & team invariants
    │   └── scripts/
    │       ├── Inspect-DotNetSolution.ps1      # Parses .sln/.slnx/.csproj/.vbproj, SDK vs .NET Fx 4.x, MSBuild vs dotnet CLI
    │       ├── Invoke-DotNetQualityGate.ps1    # Unified build + test + NuGet vulnerability gate
    │       └── Compact-SkillMemory.py          # Anti-bloat curator validator: enforces memory line caps & schema health
    │
    ├── dotnet-orchestrator/                    # Pod 01: Chief Architect, Planner & Multi-Agent Workflow Coordinator
    ├── vbnet-csharp-modernizer/                # Pod 02: VB.NET <-> C# Polyglot, .NET Fx 4.x -> .NET 8/10 & Legacy Extraction
    ├── backend-dotnet-agent/                   # Pod 03: ASP.NET Core Web API, Minimal API, MVC Controllers, Console & Workers
    ├── winforms-desktop-agent/                 # Pod 04: WinForms (C# & VB.NET) + WPF Desktop UI, Designer Safety & MVP/MVVM
    ├── web-frontend-agent/                     # Pod 05: ASP.NET Core Razor Views, Blazor, Tailwind/Bootstrap, TS & SPA UI
    ├── data-persistence-agent/                 # Pod 06: EF Core + Dapper Hybrid, Legacy ADO.NET/DataSets, Migrations & SQL
    ├── debugger-diagnostics-agent/             # Pod 07: Root-Cause Crash, Deadlock, Memory/GDI+ Leak & Binding Investigator
    ├── qa-testing-agent/                       # Pod 08: xUnit/NUnit/MSTest (C# & VB.NET), Integration, Playwright & TDD
    ├── security-auditor-agent/                 # Pod 09: Read-Only AppSec, SQLi/XSS/CSRF/AuthZ, Roslyn & CVE Auditor
    └── devops-release-agent/                   # Pod 10: MSBuild, CI/CD, IIS/Docker, ClickOnce/MSIX & Migration Bundles
```

---

## 3. Standard Internal Anatomy of Every Skill-Agent Pod

Every pod inside `.skills/<pod-name>/` follows one self-contained layout so each specialist owns its instructions, reference manuals, scripts, live scratch workspace, test harness, `skill-creator` evaluations, and growing memory:

```text
.skills/<pod-name>/
├── SKILL.md                    # Tier-2 (<400 lines): Dual Skill Playbook + Subagent Role Persona
├── references/                 # Tier-3 (unlimited): Deep framework guides loaded strictly on demand
├── scripts/                    # Deterministic PowerShell / Python automation & validation helpers
├── assets/                     # Starter templates, checklists, boilerplate scaffolds
├── scratch/                    # Pod-private working sandbox (prototypes, mockups, SQL dry-runs, repros)
├── testing/                    # Pod-specific verification scripts, test fixtures & quality checks
├── evals/                      # skill-creator benchmark suite
│   ├── evals.json              # Realistic C#/VB.NET prompts + objective expectations (grows over time!)
│   └── trigger-evals.json      # 20 should-trigger / near-miss queries for description optimization
└── memory/                     # Self-Evolving Intelligence Store ("Grows on Every Prompt")
    ├── distilled-rules.md      # High-signal learned rules (auto-loaded with SKILL.md; hard cap <= 120 lines)
    ├── proven-patterns.md      # Battle-tested code/UI/SQL recipes discovered across real tasks
    └── episodic-log.jsonl      # Structured append-only log of bugs solved, preferences & lessons
```

> [!TIP]
> **`quick_validate.py` Compatibility Guarantee:**
> Every `SKILL.md` frontmatter must strictly follow `.skills/skill-creator/scripts/quick_validate.py` rules:
> - Allowed YAML keys only: `name`, `description`, `license`, `allowed-tools`, `metadata`, `compatibility`.
> - `name`: lowercase kebab-case (`<= 64` chars) matching the exact folder name.
> - `description`: pushy, high-precision third-person trigger description (`<= 1024` chars) with **zero `<` or `>` angle brackets** (write `IOptions of T` or `WebApplicationFactory` instead of generic brackets in YAML `description`).

---

## 4. Deep Per-Pod Analysis: Responsibilities, `scratch/`, `testing/`, `references/` & `memory/`

### Pod 01: `.skills/dotnet-orchestrator/` — Chief Architect & Workflow Coordinator
- **Dual Role:** Conducts the upfront "Grill / Ambiguity Check", decomposes systems into vertical tracer-bullet slices, writes shared DTO/API/DB contracts to `_shared/blackboard/03-contracts.md`, and coordinates parallel subagents or `run_workflow` Python scripts.
- **`references/`:** `architecture-decision-matrix.md` (Clean Architecture vs. Vertical Slice vs. Modular Monolith vs. WinForms MVP/MVVM), `sdlc-workflow-playbooks.md`.
- **`scripts/`:** `feature_workflow.py`, `debug_workflow.py`, `audit_workflow.py` (executable `run_workflow` multi-agent pipelines).
- **`scratch/`:** Dependency DAG drafts, system sequence diagrams, trade-off tables before finalizing ADRs.
- **`testing/`:** Routing-table verification script confirming sample C#, VB.NET, WinForms, MVC, and SQL prompts map to the right pod combinations.
- **`memory/`:** Learns your preferred project structure, naming conventions, layer boundaries, and architectural defaults.

### Pod 02: `.skills/vbnet-csharp-modernizer/` — VB.NET, Legacy `.NET Fx` & Polyglot Specialist
- **Dual Role:** Guards VB.NET excellence (`Option Strict On`, `Option Explicit On`, `Option Infer On`, `WithEvents`/`Handles`, `My` namespace, VB `Nothing` value-type semantics, `Async Function` vs `Async Sub`, XML literals, COM/Excel/Word interop) and leads incremental `.NET Framework 4.x` -> `.NET 8/9/10` SDK-style migrations & C# <-> VB.NET multi-project interop.
- **`references/`:** `vbnet-strict-idioms.md`, `csharp-vb-interop-gotchas.md`, `netfx-to-sdk-migration.md`, `god-form-strangler-playbook.md`.
- **`scripts/`:** `Test-VbNetStrictCompliance.ps1` (scans `.vbproj` and `.vb` files for missing `Option Strict On`, late-binding hazards, and `packages.config` legacy references).
- **`scratch/`:** Side-by-side VB.NET <-> C# translation sandboxes, COM `Marshal.ReleaseComObject` wrapper drafts, `.vbproj`/`.csproj` upgrade previews before touching production project files.
- **`testing/`:** Polyglot compilation fixtures verifying VB.NET <-> C# `CLSCompliant` public APIs, optional parameter traps, and event handler wiring.
- **`memory/`:** Accumulates legacy codebase quirks, `Module` global dependencies, VB6-era helper replacements, and safe refactoring seams.

### Pod 03: `.skills/backend-dotnet-agent/` — API, MVC Backend, Console & Worker Specialist
- **Dual Role:** Implements idiomatic C# & VB.NET backends: ASP.NET Core Web API, Minimal APIs, FastEndpoints, MVC Controllers/Filters, SignalR, gRPC, JWT/Cookie/OIDC Auth, `ProblemDetails` (RFC 9457), `IOptions` configuration, Console CLIs (`Spectre.Console` / `System.CommandLine`), `BackgroundService` / `System.Threading.Channels`, and Windows Services (`UseWindowsService()` / `ServiceBase`).
- **`references/`:** `aspnetcore-api-best-practices.md`, `console-and-worker-services.md`, `resilience-caching-auth.md`.
- **`scripts/`:** `Test-ApiEndpointsSmoke.ps1` (probes OpenAPI/health/endpoint responses and checks `CancellationToken` & `ProblemDetails` usage).
- **`scratch/`:** Draft OpenAPI schemas, `.http` request collections, middleware pipeline ordering maps, background queue backpressure math.
- **`testing/`:** DI service-graph validation patterns, API contract smoke tests, graceful-shutdown cancellation tests.
- **`memory/`:** Stores your preferred API envelope shapes, validation library (`FluentValidation` vs `DataAnnotations`), logging format (`Serilog`/`ILogger`), and auth patterns.

### Pod 04: `.skills/winforms-desktop-agent/` — WinForms (C# & VB.NET) & WPF Desktop UI Specialist
- **Dual Role:** Builds fast, responsive, business-grade WinForms and WPF applications across `.NET Framework 4.x` and Modern `.NET Windows`. Protects Visual Studio Designer serialization (`InitializeComponent()` in `.Designer.cs`/`.Designer.vb` + `.resx`), decouples Forms via **MVP (Model-View-Presenter)** or **MVVM** (`CommunityToolkit.Mvvm` / modern .NET WinForms Command & DataBinding), enforces PerMonitorV2 High-DPI scaling, prevents UI-thread freezes (`Async`/`Await` without `.Result` deadlocks; safe `InvokeRequired`/`BeginInvoke`), prevents GDI+ handle leaks (`Dispose`), and optimizes keyboard-first data entry (`TabIndex`, `ErrorProvider`, `DataGridView` double-buffering/virtual mode, 3rd-party suites like DevExpress/Telerik/Syncfusion/RDLC).
- **`references/`:** `winforms-designer-safety.md`, `mvp-mvvm-desktop-architecture.md`, `highdpi-threading-gdi.md`, `wpf-xaml-patterns.md`.
- **`scripts/`:** `Test-WinFormsDesignerSafety.ps1` (verifies `InitializeComponent()` contains zero custom `if`/`for`/DB calls, checks matching `.Designer.*` + `.resx` pairs, and flags cross-thread control mutations or `.Result`/`.Wait()` on UI handlers).
- **`scratch/`:** Form wireframes, control `TableLayoutPanel`/`FlowLayoutPanel` grid layouts, TabOrder matrices, `IView` + `Presenter` interface drafts before editing `.Designer` files.
- **`testing/`:** Headless MVP Presenter unit test harnesses and Designer file parser checks.
- **`memory/`:** Remembers your exact form layout taste, shortcut-key standards, grid styling, report viewer patterns, and custom control quirks.

### Pod 05: `.skills/web-frontend-agent/` — Razor MVC, Blazor & Modern Web UI Specialist
- **Dual Role:** Crafts polished, accessible, responsive web interfaces—ASP.NET Core MVC Razor Views (`.cshtml`, Tag Helpers, ViewComponents, Partial Views, unobtrusive validation), Blazor (SSR, Interactive Server, WebAssembly), CSS/Tailwind/Bootstrap, TypeScript/HTMX, and React/Angular/Vue SPAs—and delegates live visual & interactive checks to the `browser` subagent.
- **`references/`:** `mvc-razor-taghelpers.md`, `blazor-render-modes-state.md`, `ui-craft-accessibility-anti-slop.md`.
- **`scripts/`:** `Test-RazorAndWebAssets.ps1` (checks missing `@Html.AntiForgeryToken()` / Tag Helper antiforgery, broken static asset paths, unclosed Razor sections, and accessibility basics).
- **`scratch/`:** **Dedicated Web UI Sandbox!** Standalone `.html`/`.css` layout prototypes, component visual mockups, color palette & typography scale previews, responsive grid experiments, and DOM state notes—letting the agent iterate visually in `scratch/` before touching production Views/Components.
- **`testing/`:** Browser verification checklists (mobile/desktop viewports, keyboard focus states, empty/loading/error UI states, console error zero-tolerance).
- **`memory/`:** Grows your custom design system tokens, preferred CSS utility conventions, table/modal UX patterns, and anti-generic-UI rules.

### Pod 06: `.skills/data-persistence-agent/` — EF Core, Dapper, ADO.NET & SQL Specialist
- **Dual Role:** Designs normalized schemas, composite/filtered indexes, zero-downtime migrations, and the **Hybrid .NET Data Pattern**: EF Core for write commands/migrations (`AsNoTracking`, split queries, `ExecuteUpdate`/`ExecuteDelete`), Dapper for high-speed reporting DTO projections, and rock-solid parameterized **ADO.NET** (`SqlConnection`, `SqlCommand`, `SqlTransaction`, `DataTable`/`DataSet`) for existing WinForms & VB.NET systems across SQL Server, PostgreSQL, SQLite, MySQL, and Oracle.
- **`references/`:** `efcore-dapper-hybrid-playbook.md`, `legacy-adonet-datasets-safety.md`, `sql-indexing-deadlocks-migrations.md`.
- **`scripts/`:** `Scan-DataLayerRisks.ps1` (flags SQL string concatenation/interpolation, missing `AsNoTracking` on read queries, undisposed `SqlConnection`/`SqlDataReader`, and `Database.Migrate()` in startup code).
- **`scratch/`:** ER diagrams, raw SQL tuning drafts, execution plan analyses, up/down migration dry-run scripts.
- **`testing/`:** Repository/query integration harnesses (SQLite in-memory / LocalDB / `Testcontainers`) and concurrency/optimistic-locking verification checks.
- **`memory/`:** Records database naming conventions, decimal precision standards (currency/inventory), tenant isolation filters, and slow-query fixes.

### Pod 07: `.skills/debugger-diagnostics-agent/` — Scientific Root-Cause Debugger
- **Dual Role:** Runs hypothesis-driven diagnostics for crashes, wrong outputs, deadlocks, memory leaks, and deployment failures across C# and VB.NET: WinForms `WindowsFormsSynchronizationContext` deadlocks, `ObjectDisposedException` on async callbacks, GDI+ handle exhaustion (`10,000` USER/GDI object crash), EF Core `InvalidOperationException` tracking conflicts, `FileLoadException` assembly binding mismatches, and IIS `500.30` / `502.5` startup failures.
- **`references/`:** `dotnet-deadlock-async-debugging.md`, `memory-and-gdi-leak-hunting.md`, `runtime-binding-iis-crashes.md`.
- **`scripts/`:** `Collect-DotNetDiagSnapshot.ps1` (gathers Event Viewer / IIS stdout logs, `dotnet --info`, binding configs, and recent `git diff` hotspots).
- **`scratch/`:** **Crash & Repro Lab!** Stack-trace call chains, hypothesis matrices, thread-wait timelines, and minimal standalone reproduction scripts.
- **`testing/`:** Regression repro scripts proving the bug reproduces *before* the patch and passes *after* the patch.
- **`memory/`:** Builds a high-value root-cause encyclopedia of tricky bugs encountered in your projects so identical failure classes are diagnosed instantaneously next time.

### Pod 08: `.skills/qa-testing-agent/` — Automated Testing, TDD & UI Regression Specialist
- **Dual Role:** Builds fast, deterministic test suites across the full .NET pyramid—`xUnit`, `NUnit`, and `MSTest` (in both **C#** and **VB.NET**!), `WebApplicationFactory` + `Testcontainers` for real API/DB integration tests, `Playwright` for Razor/Blazor/SPA flows, and MVP Presenter / `FlaUI` harnesses for WinForms/WPF—driving strict Red -> Green -> Refactor loops.
- **`references/`:** `dotnet-unit-integration-testing.md`, `vbnet-and-winforms-testability.md`, `playwright-web-e2e-dotnet.md`.
- **`scripts/`:** `Invoke-SmartDotNetTest.ps1` (runs `dotnet test` or locates `vstest.console.exe` for `.NET Framework` test projects, parsing `.trx` failure summaries cleanly).
- **`scratch/`:** Boundary-value & equivalence-partitioning matrices, test data builders, flaky-test isolation logs.
- **`testing/`:** Self-test fixtures validating `.trx` parser and mock/fake conventions.
- **`memory/`:** Remembers your test naming convention (`Method_Scenario_Expected`), preferred mocking/assertion libraries, and domain edge cases (timezones, rounding, nullables, concurrency).

### Pod 09: `.skills/security-auditor-agent/` — Strict Read-Only AppSec & Code Quality Gate
- **Dual Role:** Independent adversarial reviewer that **never edits application code**—audits `git diff` and project configs with fresh skepticism for OWASP Top 10 (.NET): SQL Injection in ADO.NET/Dapper/FromSqlRaw, XSS (`@Html.Raw`), missing `[ValidateAntiForgeryToken]`, broken `[Authorize]` / IDOR tenant leaks, hardcoded connection strings/API keys in `App.config`/`Web.config`/`appsettings.json`, unsafe `BinaryFormatter`/`NetDataContractSerializer`, path traversal, and vulnerable NuGet packages.
- **`references/`:** `owasp-dotnet-audit-checklist.md`, `legacy-winforms-vb-security.md`.
- **`scripts/`:** `Invoke-DotNetSecurityScan.ps1` (non-mutating scan for secret patterns, insecure .NET APIs, missing antiforgery/auth attributes, and `dotnet list package --vulnerable`).
- **`scratch/`:** Audit reports, STRIDE threat matrices, diff review checklists (the *only* place this pod writes temporary notes besides `memory/`).
- **`testing/`:** Vulnerable vs. secure C#/VB snippet fixtures to verify scanner accuracy.
- **`memory/`:** Tracks accepted risk decisions, approved auth architectures, and recurring security anti-patterns to watch closely.

### Pod 10: `.skills/devops-release-agent/` — Build, Packaging, CI/CD & Production Readiness Specialist
- **Dual Role:** Owns reproducible builds and safe production rollouts across desktop and cloud/on-prem servers: `Directory.Build.props` / centralized package management (`Directory.Packages.props`), GitHub Actions & Azure DevOps YAML pipelines, IIS Windows Server Hosting Bundle + Kestrel + Docker containers, **EF Core Migration Bundles** (never running `Database.Migrate()` on multi-node startup), ClickOnce / MSIX / Velopack / WiX installers for WinForms & WPF, code signing checks, `/health` probes, and rollback runbooks.
- **`references/`:** `cicd-msbuild-packaging.md`, `desktop-installers-clickonce-msix.md`, `iis-docker-zero-downtime-deploy.md`.
- **`scripts/`:** `Test-ReleaseReadiness.ps1` (validates `dotnet publish` / MSBuild Release configuration, checks config transforms, verifies migration bundle safety, and checks assembly version stamping).
- **`scratch/`:** Pipeline YAML drafts, `Dockerfile` multi-stage experiments, `web.config` / ClickOnce manifest dry-runs.
- **`testing/`:** Publish output smoke checks (verifying required native DLLs, `.deps.json`, `.runtimeconfig.json`, or `.NET Fx` `bin\Release` completeness).
- **`memory/`:** Stores your deployment targets (IIS, Linux Docker, LAN file-share ClickOnce, standalone `.exe`), versioning scheme, and release sign-off checklist.

---

## 5. How the "Scalable & Growing on Every Prompt" Intelligence Engine Works

Static prompts plateau on Day 1; naive append-only memory rots by Prompt 50. Our **4-Stage ACE (Agentic Context Engineering) Lifecycle** lets every pod get measurably smarter with every prompt while keeping active token usage flat forever:

```mermaid
flowchart LR
    RUN["1. Execute Task (Load SKILL.md + distilled-rules.md <= 120 lines)"] --> OBS["2. Observe Delta (Bug Root Cause, User Correction, New Pattern)"]
    OBS --> DIST["3. Distill & Grow"]
    DIST --> LOG["Append episodic-log.jsonl"]
    DIST --> RULE["Refine memory/distilled-rules.md"]
    DIST --> PAT["Save snippet to memory/proven-patterns.md"]
    DIST --> EVAL["Add regression case to evals/evals.json"]
    RULE --> COMP["4. Compact-SkillMemory.py (When > 120 lines)"]
    COMP --> PROM["Merge duplicates & graduate deep docs into references/"]
```

1. **Fast Tier-2 Recall:** On activation, a pod loads `SKILL.md` + `memory/distilled-rules.md` (`<= 120 lines`). Zero noisy history is loaded.
2. **Clean Workspace Isolation:** Every pod works inside its own `scratch/` folder during execution, keeping your application repository clean and preventing intermediate trial-and-error from polluting other agents.
3. **Automatic Delta Distillation (Every Substantive Prompt):** When a prompt uncovers a user preference, a legacy VB.NET/WinForms nuance, a tricky bug, or a high-leverage pattern, the pod logs 1 structured JSON line to `episodic-log.jsonl`, updates a crisp rule in `distilled-rules.md`, and (for subtle bugs) appends a regression scenario to `evals/evals.json`.
4. **Deterministic Compaction & Promotion (`Compact-SkillMemory.py`):** Enforces hard line budgets on `distilled-rules.md`, flags contradictory or duplicate entries, and graduates mature domain recipes into `references/` (Tier-3 on-demand knowledge) so the system scales cleanly across **hundreds or thousands of prompts**.

---

## 6. Execution Plan for `@[.skills/skill-creator/SKILL.md]`

When you instruct `@[.skills/skill-creator/SKILL.md]` to build this plan, execute it in **5 structured stages**:

| Stage | Action Using `skill-creator` Standards | Verification |
| :--- | :--- | :--- |
| **Stage 1: Shared Foundation & Auto-Discovery** | Create `AGENTS.md`, `.agents/skills.json` (pointing to `.skills`), and `.skills/_shared/` (`blackboard/`, `memory/`, `Inspect-DotNetSolution.ps1`, `Invoke-DotNetQualityGate.ps1`, `Compact-SkillMemory.py`). | Run PowerShell syntax & execution smoke test on empty/sample `.NET` metadata and test `Compact-SkillMemory.py`. |
| **Stage 2: Author All 10 Self-Contained Pods in `.skills/`** | For each of the 10 pods, create `SKILL.md` (`<400 lines`, pushy trigger `description`, zero `<`/`>` in YAML description), `references/*.md`, `scripts/*`, `assets/`, `scratch/.gitkeep` + README, `testing/`, and initialized `memory/` (`distilled-rules.md`, `proven-patterns.md`, `episodic-log.jsonl`). | Run `python ".skills/skill-creator/scripts/quick_validate.py" ".skills/<pod>"` across **all 10 pods** — must pass `10/10`! |
| **Stage 3: Author `evals/evals.json` & `trigger-evals.json` Per Pod** | Create realistic C# & VB.NET evaluation prompts (`evals/evals.json` following `.skills/skill-creator/references/schemas.md`) and 20 trigger queries (`trigger-evals.json`) for the pods covering WinForms VB.NET, ASP.NET Core API/MVC, Web UI, Data, Debugging, and Orchestration. | Validate all JSON files against `schemas.md`. |
| **Stage 4: Run `skill-creator` With-Skill vs. Baseline Evals & Viewer** | Execute representative multi-stack test cases (e.g., *VB.NET WinForms God-Form refactor + Designer safety*, *ASP.NET Core API + EF Core/Dapper + Razor UI slice*, *Async UI deadlock diagnosis*) in parallel (`with_skill` vs `without_skill`), grade expectations into `grading.json`, aggregate via `aggregate_benchmark.py`, and generate the static HTML review dashboard via `eval-viewer/generate_review.py --static`. | Deliver interactive benchmark HTML report + pass-rate delta summary for review. |
| **Stage 5: Iterate & Package** | Refine any instructions where baseline/with-skill gaps appear, verify `@orchestrator.md` routing end-to-end, and confirm all `.skills/` pods are live and auto-discovered. | Confirm `10/10` valid pods + verified `@orchestrator.md` assignment flow. |

---

## 7. Ready-to-Use Prompt to Kick Off `@[.skills/skill-creator/SKILL.md]`

Once this plan looks exactly how you want it, simply send:

> `Use @[.skills/skill-creator/SKILL.md] to build the complete .skills agent-skill ecosystem and shared infrastructure defined in @[PLAN.md] and wire it to @[orchestrator.md].`
