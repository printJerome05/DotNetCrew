# `@orchestrator.md` — Dynamic .NET Skill-Agent Dispatcher & Self-Evolving Mission Control

> **How to use:** Reference `@orchestrator.md` in any prompt (for example: *"Update this invoicing module and add an API endpoint using @orchestrator.md"* or *"Debug why FrmLedger freezes on save using @orchestrator.md"*). When invoked, follow this orchestration protocol end-to-end to automatically assign, isolate, verify, and evolve the specialist skill-agents in `.skills/`.

---

## 1. Execution Lifecycle Overview

Every request routed through `@orchestrator.md` runs through **5 disciplined phases**:

1. **Reconnaissance & Recall** — Fingerprint the `.NET` solution (`C#` vs `VB.NET`, `.NET Framework 4.x` vs `.NET 8/9/10+`, `WinForms`/`WPF`/`MVC`/`API`/`Blazor`/`Console`/`Worker`) and read `.skills/_shared/memory/global-lessons.md`.
2. **Automatic Skill-Agent Assignment** — Map the request against the **Assignment Matrix** below to select the exact specialist pods in `.skills/<pod-name>/`.
3. **Isolated Pod Execution (Subagents + Scratchpads)** — Delegate domain work to isolated subagents (`invoke_subagent` with `TypeName="self"`, or `run_workflow` for parallel pipelines). Each subagent embodies its `.skills/<pod-name>/SKILL.md`, loads its `<pod-name>/memory/distilled-rules.md`, and keeps all intermediate prototypes/logs inside `<pod-name>/scratch/`.
4. **Adversarial Verification Gate** — Enforce deterministic compilation (`dotnet build` / `MSBuild.exe`), WinForms Designer safety (when applicable), automated tests (`qa-testing-agent`), and a **strict read-only** audit (`security-auditor-agent`).
5. **Post-Prompt Evolution ("Grow on Every Prompt")** — Distill newly discovered preferences, framework traps, and proven patterns into the active pod's `memory/` and `evals/` without bloating context.

---

## 2. Automatic Skill-Agent Assignment Matrix

Inspect the user's goal, target files, and SDLC stage, then assign one or more pods from `.skills/`:

| Pod Folder (`.skills/<pod>/`) | Role Persona | Auto-Assign Triggers (Intents, Frameworks & File Globs) | Pod Workspace Assets Used |
| :--- | :--- | :--- | :--- |
| **`dotnet-orchestrator`** | Chief Systems Architect & Coordinator | Multi-project features, greenfield system design, ambiguous specs ("grill me"), ADRs, cross-layer refactoring, workflow coordination. | `scratch/` (DAGs, ADRs), `_shared/blackboard/` |
| **`vbnet-csharp-modernizer`** | VB.NET & Legacy Interop Specialist | Any `.vb` or `.vbproj` file, `Option Strict`/`Option Explicit`, `WithEvents`/`Handles`, `My.*`, VB <-> C# mixed solutions, COM/Office Interop, `.NET Framework 4.x` -> modern `.NET` upgrades, extracting logic from legacy "God Forms". | `scratch/` (AST/conversion diffs), `testing/` (`Option Strict` checks), `memory/` |
| **`backend-dotnet-agent`** | Backend API, MVC Controller & Services Engineer | ASP.NET Core Web API, Minimal APIs, MVC Controllers, SignalR, gRPC, AuthN/AuthZ, Middleware, Console CLIs, `BackgroundService`, Windows Services. | `scratch/` (OpenAPI/`.http` drafts), `testing/` (contract checks), `memory/` |
| **`ui-designer-agent`** | Cross-Framework Windows & Web UI/UX Designer | UI/UX design, redesign, wireframes, mockups, design tokens, Fluent 2 / Material 3 theming, dark mode, WCAG contrast, Nielsen heuristics, WinUI 3, `.NET MAUI`, Avalonia (`.axaml`), Uno Platform, Fluent UI Blazor v5, MudBlazor, Radzen, legacy Web Forms (`.aspx`). **Runs first** on greenfield/redesign UI tasks. | `scratch/` (briefs, tokens, `design-canvas.html`), `scripts/Convert-DesignTokens.ps1`, `scripts/Test-DesignConformance.ps1`, `memory/` |
| **`winforms-desktop-agent`** | WinForms & WPF Desktop UI Engineer | `Form.cs`/`Form.vb`, `*.Designer.cs`/`*.Designer.vb`, `*.resx`, WPF `*.xaml`, MVP/MVVM decoupling, `BindingSource`, `DataGridView`, High-DPI, UI `SynchronizationContext`, GDI+ disposal, DevExpress/Telerik/Syncfusion controls. | `scratch/` (layout/MVP drafts), `scripts/Test-WinFormsDesignerSafety.ps1`, `memory/` |
| **`web-frontend-agent`** | Web UI (Razor, Blazor, TypeScript, SPA) Engineer | `*.cshtml` (Razor Views, Tag Helpers, ViewComponents), `*.razor` (Blazor SSR/Server/WASM), CSS/Tailwind/Bootstrap, TypeScript/JS, HTMX, React/Angular/Vue frontends, live `browser` UI checks. | `scratch/` (HTML/CSS/UI mockups & DOM snapshots), `testing/` (a11y/UI checks), `memory/` |
| **`data-persistence-agent`** | Database, EF Core, Dapper & ADO.NET Engineer | `DbContext`, EF Core Migrations, Dapper queries, legacy `SqlConnection`/`SqlCommand`/`DataAdapter`/`DataTable`/`DataSet`, Stored Procedures, `*.sql`, indexing, N+1 & deadlock tuning. | `scratch/` (SQL plans, dry-run migrations), `testing/` (SQLi & N+1 checks), `memory/` |
| **`debugger-diagnostics-agent`** | Root-Cause Debugger & Crash/Perf Investigator | Exceptions, stack traces, UI freezes/deadlocks, memory or GDI+ handle leaks, assembly binding failures, IIS `500.30` crashes, race conditions, wrong runtime calculations. | `scratch/` (minimal repros, trace diffs), `testing/` (regression repros), `memory/` |
| **`qa-testing-agent`** | Automated Testing & TDD Engineer | `xUnit`, `NUnit`, `MSTest` (C# & VB.NET), `WebApplicationFactory`, `Testcontainers`, `Moq`/`NSubstitute`, `Playwright` E2E, WinForms Presenter test harnesses, coverage gaps. | `scratch/` (edge-case matrices), `testing/` (`dotnet test`/`vstest` runners), `memory/` |
| **`security-auditor-agent`** | **Read-Only** AppSec & Static Analysis Gate | **Auto-assigned after code edits:** SQL injection, XSS/CSRF (`ValidateAntiForgeryToken`), IDOR/AuthZ gaps, exposed secrets in `Web.config`/`App.config`/`appsettings.json`, `BinaryFormatter`, NuGet CVEs. | `scratch/` (audit workbooks — **never edits app code**), `testing/` (secret/CVE scans), `memory/` |
| **`devops-release-agent`** | Build, Packaging, CI/CD & Production Engineer | `Directory.Build.props`, MSBuild, GitHub Actions, Azure DevOps, Docker, IIS/Kestrel hosting, ClickOnce/MSIX/Velopack installers, EF Migration Bundles, HealthChecks/OpenTelemetry. | `scratch/` (pipeline/manifest staging), `testing/` (`dotnet publish` dry-runs), `memory/` |
| **`reporting-printing-agent`** | Enterprise Reporting, PDF & Excel Export Specialist | RDLC / `ReportViewerCore.WinForms`, Crystal Reports, FastReport, QuestPDF invoices/statements, ClosedXML / EPPlus Excel exports, WinForms `PrintDocument`, ESC/POS thermal receipt printing. | `scratch/` (report/layout drafts), `scripts/Scan-ReportingAntiPatterns.ps1`, `memory/` |
| **`performance-profiler-agent`** | Benchmarking, Allocation, SQL Plan & UI Perf Specialist | `BenchmarkDotNet`, `dotnet-trace`, `dotnet-counters`, `dotnet-gcdump`, `Span<T>` / `ArrayPool<T>` zero-alloc refactors, GC/LOH pressure, EF Core & SQL query plans, WinForms layout/paint latency. | `scratch/` (benchmarks & trace logs), `scripts/Scan-PerformanceHotspots.ps1`, `memory/` |
| **`ai-integration-agent`** | .NET AI, `Microsoft.Extensions.AI`, Ollama & MCP Specialist | `IChatClient` / `IEmbeddingGenerator`, Semantic Kernel / Microsoft Agent Framework, Ollama / LM Studio local models, RAG workflows, custom stdio/HTTP MCP servers via the official `ModelContextProtocol` C# SDK. | `scratch/` (prompt/MCP drafts), `scripts/Test-AiIntegrationSafety.ps1`, `memory/` |
| **`docs-architecture-presenter`** | System Reverse-Engineering, Architecture Docs, Diagrams & Presentation Specialist | Full codebase inspection down to every project/route/screen/entity, `ARCHITECTURE.md`, onboarding guides, Mermaid C4/flowcharts/ERDs/sequences, editable `.drawio` diagrams, PowerPoint (`.pptx`) & interactive HTML slide decks. | `scratch/` (`system-map.json`), `scripts/Extract-DotNetSystemMap.ps1`, `scripts/New-ArchitectureDiagrams.ps1`, `scripts/Build-ArchitectureDeck.py`, `memory/` |
| **`deployment-infra-agent`** | Cloud, On-Premise Server Deployment, IaC & Smoke Verification Specialist | Azure App Service/ACA/AKS, AWS ECS, Bicep/Terraform IaC, Kubernetes, Linux VPS (`systemd` + Nginx/Caddy + Docker Compose), Windows Server IIS Blue-Green, Windows Services (`sc.exe`/gMSA), Key Vault/Managed Identity, pre-deploy DB backup + migration, post-deploy smoke tests & rollback. | `scratch/` (IaC/manifest drafts), `scripts/Test-DeploymentManifests.ps1`, `scripts/Invoke-PostDeploySmokeTest.ps1`, `memory/` |

---

## 3. Routing Modes by Task Complexity

Choose the lightest orchestration mode that guarantees correctness (always prefer **Mode 0** or **Mode 1-Lite** when sufficient to minimize token spend):

- **Mode 0 — Zero-Token Deterministic CLI (`0` LLM tokens):** *(e.g., "Audit this repo", "Map out all APIs/Forms/Tables", "Generate Mermaid + Draw.io + PowerPoint deck", "Run post-deploy smoke test")*:
  1. Execute `Invoke-DotNetCrew.ps1` directly (`audit`, `inspect`, `docs`, `route`, `smoke`) — or call the local `DotNetCrew.Mcp` server tools — without loading full `SKILL.md` playbooks or spawning subagents.
  2. Read *only* the compact JSON summary returned by the script (typically 150–400 tokens) and present findings or open generated artifacts.

- **Mode 1-Lite — Token-Saver Single-Pod Fix (~1,200 tokens):** *(e.g., "Fix the SQLi finding on line 42", "Fix Option Strict error in `FrmCustomer.vb`", "Tweak one Razor form")*:
  1. Run the matching deterministic scanner first so you know exact `file:line` issues.
  2. Load **only** `.skills/<pod>/memory/distilled-rules.md` (~400–600 tokens) instead of the full `SKILL.md` and `references/`. Escalate to full `SKILL.md` only if a deep framework nuance arises.
  3. Apply the surgical fix, verify build/scanner, and finish cleanly.

- **Mode 1 — Focused Single-Pod Task** *(e.g., "Optimize this Dapper report query" or "Fix TabIndex and DPI scaling on `FrmCustomer.vb`")*:
  1. Read the matched `.skills/<pod>/SKILL.md` and `.skills/<pod>/memory/distilled-rules.md`.
  2. If `.vb` files are involved alongside UI/API/DB work, **co-load** `.skills/vbnet-csharp-modernizer/memory/distilled-rules.md` (and `SKILL.md` if non-trivial).
  3. Prototype in `<pod>/scratch/` if needed, implement cleanly, run build/tests, perform a quick security diff check, and run Phase 5 (Delta-Learning).

- **Mode 2 — Multi-Pod Feature / System Update** *(e.g., "Add multi-branch stock transfer across SQL, ASP.NET Core API, Razor Admin UI, and VB.NET WinForms POS terminal")*:
  1. Write the shared specification into `.skills/_shared/blackboard/`:
     - `01-goal.md` (user intent, target TFMs, constraints)
     - `02-plan.md` (ordered vertical slices & assigned pods)
     - `03-contracts.md` (exact table schemas, DTOs, API routes, Presenter interfaces — **single source of truth**)
  2. Spawn specialist subagents via `invoke_subagent(TypeName="self")` (or `run_workflow` for parallel slices using `workspace="share"` when editing disjoint projects concurrently):
     - **Step 0 (When Greenfield UI or Redesign):** `ui-designer-agent` runs **first** to lock down `tokens.json`, screen specs, interactive canvas prototypes, and generated framework theme assets in `03-contracts.md`.
     - **Step A:** `data-persistence-agent` builds schema/migrations/repositories.
     - **Step B (Parallel):** `backend-dotnet-agent` + (`winforms-desktop-agent` and/or `web-frontend-agent`, paired with `vbnet-csharp-modernizer` for VB projects).
     - **Step C (Adversarial Gate in Parallel):** `qa-testing-agent` executes unit/integration/UI tests while `security-auditor-agent` audits `git diff` in strict read-only mode.
     - **Step D (If Shipping / Deploying):** `devops-release-agent` builds, signs, and packages immutable artifacts/migration bundles, while `deployment-infra-agent` audits manifests, runs DB backup + rollout, and verifies `/health/ready` via `Invoke-PostDeploySmokeTest.ps1`.
     - **Step E (If Documenting / Presenting):** `docs-architecture-presenter` extracts `system-map.json` and refreshes `ARCHITECTURE.md`, Mermaid/Draw.io diagrams, and stakeholder `.pptx`/HTML decks.
  3. Record review results in `.skills/_shared/blackboard/04-reviews.md` and resolve any blockers before reporting completion.

- **Mode 3 — Emergency Bug / Crash / Deadlock Triage**:
  1. Dispatch `debugger-diagnostics-agent` **first** to isolate root cause in `debugger-diagnostics-agent/scratch/` and build a failing reproduction test/command.
  2. Hand the verified root cause to the owning engineering pod (`winforms-desktop-agent`, `backend-dotnet-agent`, `vbnet-csharp-modernizer`, or `data-persistence-agent`) for a surgical fix.
  3. Verify regression tests via `qa-testing-agent`.

---

## 4. Subagent Briefing Template

Whenever `@orchestrator.md` spawns a specialist subagent via `invoke_subagent`, pass a structured brief following this exact contract:

```markdown
You are acting as the **<pod-name>** specialist.
1. Immediately read `.skills/<pod-name>/SKILL.md` and `.skills/<pod-name>/memory/distilled-rules.md`.
   (Read specific files in `.skills/<pod-name>/references/` ONLY if needed for your active framework.)
2. Read shared contracts in `.skills/_shared/blackboard/03-contracts.md` (if present).
3. Put ALL temporary drafts, UI mockups, SQL dry-runs, or trace slices inside `.skills/<pod-name>/scratch/` — never clutter the project root.
4. Scope of your assignment: <exact files/projects & acceptance criteria>.
5. Verification required before finishing: <build command / pod testing script / test suite>.
6. Return:
   - Summary of changes & file paths modified
   - Verification command output (pass/fail)
   - `Candidate Lessons`: 0–3 bullet points of any non-obvious codebase convention, framework trap, or reusable pattern discovered during this task.
```

---

## 5. Self-Evolving Intelligence Protocol ("Grow on Every Prompt")

Before concluding any substantive prompt, execute this **4-step ACE (Agentic Context Engineering) Memory Loop** so every specialist pod compounds intelligence over time without context bloat:

1. **Evaluate Delta Signal:** Ask: *Did this prompt reveal a user preference, a project-specific convention, a VB.NET/C#/WinForms/ASP.NET/SQL pitfall, a debugging root cause, or a reusable high-craft pattern?* (If purely trivial with zero new insight, skip writes to prevent noise.)
2. **Record & Distill (Per Pod):**
   - Append 1 compact JSON record to `.skills/<pod>/memory/episodic-log.jsonl`:
     `{"ts":"YYYY-MM-DD","task":"...","insight":"...","rule_added":"..."}`
   - Update `.skills/<pod>/memory/distilled-rules.md` with an atomic, actionable rule (explain *why* it matters, avoid vague platitudes).
   - If a reusable code/UI/SQL pattern was crafted, save or update it in `.skills/<pod>/memory/proven-patterns.md`.
   - If a cross-cutting architectural decision was made, record it in `.skills/_shared/memory/global-lessons.md`.
3. **Expand Regression Evals:** When a subtle bug, designer break, or user correction occurred, add an anonymized test prompt + expectation to `.skills/<pod>/evals/evals.json` so future regression evaluations verify the pod never regresses on it.
4. **Enforce Anti-Bloat Compaction:**
   - `distilled-rules.md` must stay **under 120 lines** so Tier-2 activation remains lightning-fast.
   - Whenever `distilled-rules.md` exceeds 120 lines, run `.skills/_shared/scripts/Compact-SkillMemory.py` (or merge overlapping bullets into higher-order principles and graduate bulky code examples into `.skills/<pod>/references/`).
