# SDLC Multi-Agent Workflow Playbooks & Blackboard Protocol

This guide defines exact execution playbooks for the 5 primary `.NET` engineering lifecycles plus the shared blackboard synchronization protocol across all 10 specialist pods in `.skills/`.

## Table of Contents
1. [Blackboard Synchronization & Concurrency Protocol](#1-blackboard-synchronization--concurrency-protocol)
2. [Playbook A: Greenfield & Multi-Layer Feature Delivery](#2-playbook-a-greenfield--multi-layer-feature-delivery)
3. [Playbook B: Emergency Bug, UI Freeze & Deadlock Triage](#3-playbook-b-emergency-bug-ui-freeze--deadlock-triage)
4. [Playbook C: Legacy VB.NET & .NET Framework Strangler Refactor](#4-playbook-c-legacy-vbnet--net-framework-strangler-refactor)
5. [Playbook D: Strict Red-Green-Refactor TDD Loop](#5-playbook-d-strict-red-green-refactor-tdd-loop)
6. [Playbook E: Pre-Production Release & Migration Gate](#6-playbook-e-pre-production-release--migration-gate)
7. [Contract Escalation & Merge Conflict Recovery](#7-contract-escalation--merge-conflict-recovery)

---

## 1. Blackboard Synchronization & Concurrency Protocol

Multi-agent velocity collapses into compilation errors and subtle runtime bugs whenever specialists guess DTO property names, decimal precision, nullability, route prefixes, or WinForms `IView` signatures. Use `../../_shared/blackboard/` as the single coordination bus:

### Blackboard File Ownership & Lifecycle
| Blackboard File | Primary Writer | Consumers | Content Contract |
| :--- | :--- | :--- | :--- |
| `01-goal.md` | `dotnet-orchestrator` | All active pods | User intent, `Inspect-DotNetSolution.ps1` TFM/toolchain snapshot, business invariants, and explicit out-of-scope boundaries. |
| `02-plan.md` | `dotnet-orchestrator` | All active pods | Ordered vertical slices, wave numbers (Wave 0 -> Wave 3), pod assignments, and exact verification commands. |
| `03-contracts.md` | `dotnet-orchestrator` + `data-persistence-agent` | `backend-dotnet-agent`, `winforms-desktop-agent`, `web-frontend-agent`, `vbnet-csharp-modernizer`, `qa-testing-agent` | **Frozen per wave:** Exact SQL table/column DDL, `CLSCompliant` C#/VB DTO signatures, HTTP routes/`ProblemDetails` error codes, and `IView`/Presenter interfaces. |
| `04-reviews.md` | `qa-testing-agent`, `security-auditor-agent`, `devops-release-agent` | `dotnet-orchestrator` & owning pods | Deterministic build result, unit/integration test counts, OWASP findings (`CRITICAL`/`HIGH`/`MEDIUM`/`LOW`), and sign-off status. |

### Concrete Blackboard Contract Snippet (`03-contracts.md`)
Always make `03-contracts.md` specific enough that two disconnected subagents write binary-compatible code without talking to each other:

```markdown
### Slice 1: Approve Purchase Order (`PO-Approve`)
- **SQL Table (`procurement.PurchaseOrders`):**
  - `Id INT IDENTITY PRIMARY KEY`, `OrderNumber VARCHAR(32) NOT NULL UNIQUE`, `Status TINYINT NOT NULL`, `TotalAmount DECIMAL(18,4) NOT NULL`, `ApprovedByUserId NVARCHAR(64) NULL`, `ApprovedAtUtc DATETIME2(3) NULL`, `RowVersion ROWVERSION NOT NULL`
- **Shared DTO (`Procurement.Contracts`, targets `net48;net8.0`, `CLSCompliant`):**
  - `ApprovePurchaseOrderRequest(int PurchaseOrderId, string ApproverNotes, byte[] RowVersion)`
  - `PurchaseOrderSummaryDto(int Id, string OrderNumber, string StatusName, decimal TotalAmount, DateTime? ApprovedAtUtc)`
- **HTTP Endpoint (`Procurement.Api`):**
  - `POST /api/v1/purchase-orders/{id:int}/approve` -> `200 OK (PurchaseOrderSummaryDto)` | `400 ValidationProblemDetails` | `404 ProblemDetails` | `409 ProblemDetails (Concurrency conflict on RowVersion)`
- **WinForms MVP Contract (`Procurement.Desktop`):**
  - `IPurchaseOrderApprovalView`: `SelectedOrderId As Integer?`, `RowVersion As Byte()`, `Event ApproveClicked As EventHandler`, `Sub ShowConcurrencyWarning(message As String)`
```

### Parallel Workspace Isolation Rules
- **Serial Wave (`workspace="inherit"`):** Creating projects, editing `.sln`/`.slnx`, `Directory.Build.props`, `Directory.Packages.props`, shared `Contracts` assemblies, or EF Core `DbContext` migrations.
- **Parallel Wave (`workspace="share"`):** Once Wave 1 shared contracts and persistence compile cleanly, Backend API slices, WinForms Presenter/Form slices, and Web Razor/Blazor views residing in **disjoint directories** may execute concurrently, followed by workspace merge and `Invoke-DotNetQualityGate.ps1`.
- **Read-Only Audit Wave (`workspace="inherit"`):** `security-auditor-agent` never mutates application files and can safely run in parallel with non-mutating test verification.

---

## 2. Playbook A: Greenfield & Multi-Layer Feature Delivery

**Executable Workflow:** `../scripts/feature_workflow.py`
- Invoke via `run_workflow(ScriptPath=".../.skills/dotnet-orchestrator/scripts/feature_workflow.py", Description="Deliver multi-pod .NET feature slice", Args={"goal": "...", "solution_path": ".", "slices": ["backend", "winforms", "web"]})`

### Wave 0 — Reconnaissance & Contract Lock (`dotnet-orchestrator`)
1. Execute `../../_shared/scripts/Inspect-DotNetSolution.ps1` and inspect existing solution conventions.
2. Draft dependency graphs or sequence diagrams inside `../scratch/` if non-trivial.
3. Write `01-goal.md`, `02-plan.md`, and `03-contracts.md` (based on `../assets/slice-contract-template.md`).
4. Scaffold shared contract DTOs/interfaces if needed so downstream pods can compile independently.

### Wave 1 — Data Layer & Core Domain (`data-persistence-agent` + optional `vbnet-csharp-modernizer`)
1. Build domain entities, EF Core configurations/migrations, Dapper read queries, or parameterized `SqlCommand` repositories strictly matching `03-contracts.md`.
2. Run `Scan-DataLayerRisks.ps1` and confirm clean compilation.

### Wave 2 — Parallel Application & Presentation Delivery
Fan out across the active delivery channels:
- **`backend-dotnet-agent`**: Implement API endpoints/controllers, input validation, `[Authorize]` policies, `ProblemDetails` mappings, and `CancellationToken` propagation.
- **`winforms-desktop-agent`** *(co-loading `vbnet-csharp-modernizer` when `.vb`)*: Implement `I<Feature>View`, MVP Presenter, async non-blocking UI handlers, High-DPI layout safety, and verify `Test-WinFormsDesignerSafety.ps1`.
- **`web-frontend-agent`**: Prototype intricate UI states in `web-frontend-agent/scratch/`, implement Razor/Blazor/SPA components with anti-forgery tokens and keyboard/ARIA accessibility, and verify live rendering via `browser` subagent when applicable.

### Wave 3 — Adversarial Verification Gate (Parallel)
1. **`qa-testing-agent`**: Write and run unit + integration tests (`xUnit`/`NUnit`/`MSTest`, `WebApplicationFactory`, Presenter tests) covering happy path, validation failures, concurrency conflicts (`409`), and unauthorized access (`401`/`403`).
2. **`security-auditor-agent`**: Perform a strict read-only audit of `git diff` checking SQL parameterization, XSS encoding, CSRF tokens, IDOR tenant checks, secret hygiene, and NuGet CVEs.
3. Log results to `04-reviews.md` and resolve every blocker before reporting completion.

---

## 3. Playbook B: Emergency Bug, UI Freeze & Deadlock Triage

**Executable Workflow:** `../scripts/debug_workflow.py`
- Invoke via `run_workflow(ScriptPath=".../.skills/dotnet-orchestrator/scripts/debug_workflow.py", Description="Root-cause triage and verified fix", Args={"symptom": "...", "target_project": "...", "owner_pod": "winforms-desktop-agent"})`

Reject speculative fixes (`Application.DoEvents()`, arbitrary `Thread.Sleep`, broad `catch (Exception) {}`). Enforce scientific triage:

### Step 1 — Evidence Snapshot & Hypothesis Falsification (`debugger-diagnostics-agent`)
1. Run `Collect-DotNetDiagSnapshot.ps1` to capture runtime info, crash logs, binding redirects, and recent diffs.
2. Record 2–3 competing hypotheses in `debugger-diagnostics-agent/scratch/` and trace the exact call stack / synchronization context / SQL lock chain.
3. Author a minimal failing unit/integration reproduction test or deterministic CLI repro proving the root cause *before* touching production logic.

### Step 2 — Surgical Owner-Pod Remediation
Hand the proven root cause and reproduction test to the domain owner:
- WinForms/WPF `.Result` deadlock, cross-thread `InvalidOperationException`, `ObjectDisposedException`, or GDI+ handle leak -> `winforms-desktop-agent`
- VB `Nothing` default value coercion, `And` vs `AndAlso` side-effect evaluation, `WithEvents` listener leak, or COM RCW hang -> `vbnet-csharp-modernizer`
- EF Core duplicate tracked key, N+1 timeout, missing composite index, or SQL deadlock -> `data-persistence-agent`
- DI captive dependency (Scoped inside Singleton), middleware ordering bug, or Kestrel/IIS `500.30` crash -> `backend-dotnet-agent` / `devops-release-agent`

### Step 3 — Regression & Security Lock (`qa-testing-agent` + `security-auditor-agent`)
1. Verify the previously failing reproduction test passes alongside the entire existing test suite.
2. Audit the patch via `security-auditor-agent` to ensure debugging shortcuts (hardcoded bypasses, disabled certificate checks, verbose error leaks) never reach main.

---

## 4. Playbook C: Legacy VB.NET & .NET Framework Strangler Refactor

When untangling a multi-thousand-line VB.NET or C# legacy module (`FrmOrderEntry.vb`, `ModGlobalSql.vb`):

1. **Pre-Flight Compliance & Characterization (`vbnet-csharp-modernizer` + `qa-testing-agent`):**
   - Run `Test-VbNetStrictCompliance.ps1` and `Test-WinFormsDesignerSafety.ps1` to establish baseline counts.
   - Lock existing calculation/discount/rounding behavior behind characterization unit tests *before* refactoring.
2. **Seam 1 — Pure Domain Extraction (`vbnet-csharp-modernizer`):**
   - Extract business math and validation into a new `Option Strict On`, `Option Explicit On` class with zero UI or SQL imports.
3. **Seam 2 — Parameterized Data Extraction (`data-persistence-agent` + `vbnet-csharp-modernizer`):**
   - Replace inline string-concatenated `SqlCommand` / `SqlDataAdapter` blocks inside Form handlers with parameterized repository methods wrapped in `Using` blocks.
4. **Seam 3 — MVP Presenter Extraction (`winforms-desktop-agent`):**
   - Implement `I<Form>View` on the Form and move event orchestration into a testable Presenter while leaving `.Designer.vb` and `.resx` control declarations intact.
5. **Compile After Every Seam:** Run `Invoke-DotNetQualityGate.ps1` after each seam rather than batching 20 file moves blindly.

---

## 5. Playbook D: Strict Red-Green-Refactor TDD Loop

Mandatory for financial calculations, inventory costing, scheduling rules, parsers, and state machines:

1. **Red (`qa-testing-agent`):** Author failing tests covering nominal rules plus .NET edge cases (`decimal` rounding modes, VB `CInt` banker's rounding vs `Math.Round(..., MidpointRounding.AwayFromZero)`, `Nullable` / `Nothing`, leap years, timezone offsets, empty collections). Verify compilation and expected test failure.
2. **Green (Owning Engineering Pod):** Write minimal idiomatic C# or `Option Strict On` VB.NET code to turn all tests green.
3. **Refactor & Review:** Clean up naming and immutability while tests stay green, followed by `security-auditor-agent` if external inputs reach the module.

---

## 6. Playbook E: Pre-Production Release & Migration Gate

**Executable Workflow:** `../scripts/audit_workflow.py` + `devops-release-agent`

1. **Release Compilation & Test Gate:** Run `../../_shared/scripts/Invoke-DotNetQualityGate.ps1 -Configuration Release`.
2. **Zero-Downtime Migration Verification (`data-persistence-agent` + `devops-release-agent`):**
   - Confirm schema migrations follow expand-contract safety (nullable/defaulted additions before code deploy; destructive drops deferred) and generate an EF Core Migration Bundle or idempotent SQL script.
3. **AppSec & CVE Sign-Off (`security-auditor-agent`):**
   - Confirm zero secrets in tracked config files, anti-forgery + auth attributes intact, and zero unmitigated high/critical NuGet vulnerabilities.
4. **Artifact & Installer Smoke Check (`devops-release-agent`):**
   - Verify `dotnet publish -c Release` / MSBuild Release artifacts, `/health` endpoint readiness, IIS `web.config` or `Dockerfile` non-root user, or ClickOnce/MSIX High-DPI manifest integrity.

---

## 7. Contract Escalation & Merge Conflict Recovery

- **When a Specialist Finds a Contract Gap:** The pod must *not* invent divergent DTO properties or change HTTP status codes unilaterally. It reports a `CONTRACT_AMENDMENT_REQUEST` to `dotnet-orchestrator`, which updates `03-contracts.md` once and notifies affected consumer pods.
- **When Parallel Workspaces Touch Shared Files:** Keep project/reference additions (`dotnet add reference`, `Directory.Packages.props`) in Wave 0 (`dotnet-orchestrator`) before launching parallel Wave 2 pods so `.csproj`/`.vbproj` XML never suffers conflicting edits.

---

## 8. Bundled `run_workflow` Script Arguments Reference

| Workflow Script | Purpose | Supported `Args` Keys |
| :--- | :--- | :--- |
| `../scripts/feature_workflow.py` | End-to-end multi-pod feature delivery across Data, API, Desktop, Web, QA, and Security | `goal` (required string), `solution_path` (default `"."`), `slices` (array of `"backend"`, `"winforms"`, `"web"`), `include_vbnet` (boolean), `dry_run` (boolean) |
| `../scripts/debug_workflow.py` | Scientific crash/deadlock/leak triage, minimal repro creation, surgical fix, and regression gate | `symptom` (required string), `target_project` (default `"."`), `owner_pod` (optional pod folder name), `dry_run` (boolean) |
| `../scripts/audit_workflow.py` | Parallel read-only solution audit across Security, VB/SDK Modernization, Data, UI, and DevOps | `target_path` (default `"."`), `focus` (string), `tracks` (optional array of pod names), `dry_run` (boolean) |

