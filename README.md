# DotNetCrew — Self-Evolving Multi-Agent `.skills/` Suite for C# & VB.NET

[![Validate DotNetCrew Skills](https://github.com/printJerome05/DotNetCrew/actions/workflows/validate-skills.yml/badge.svg)](https://github.com/printJerome05/DotNetCrew/actions/workflows/validate-skills.yml)
[![License: Apache-2.0](https://img.shields.io/badge/License-Apache_2.0-blue.svg)](LICENSE)
[![Version](https://img.shields.io/badge/version-2.2.0-brightgreen.svg)](CHANGELOG.md)
[![Specialist Pods](https://img.shields.io/badge/specialist_pods-16-purple.svg)](#specialist-pods-skills)
[![.NET Support](https://img.shields.io/badge/.NET-Fx_4.x_%7C_8_%7C_9_%7C_10+-512BD4.svg)](#specialist-pods-skills)

A modular, progressive-disclosure engineering team of **16 specialized AI Skill-Agent Pods** for full-lifecycle **C# and VB.NET** development across both **legacy `.NET Framework 4.x`** (`MSBuild.exe` / `vstest.console.exe`) and **modern `.NET 8 / 9 / 10+`** (`dotnet` CLI).

Covers **WinForms**, **WPF**, **WinUI 3 / MAUI / Avalonia**, **ASP.NET Core MVC**, **Web API & Minimal APIs**, **Blazor**, **Console CLIs**, **Windows Services & Workers**, **EF Core + Dapper + ADO.NET**, **UI/UX Design Systems & Fluent 2 Tokens**, **Reporting & Printing (RDLC, Crystal, QuestPDF, ClosedXML)**, **Performance Profiling**, **AI/MCP Integration**, **Root-Cause Debugging**, **Automated Testing**, **Tool-Enforced Read-Only Security Auditing**, **Build & Desktop Packaging**, **Live Cloud/On-Premise Deployment & Smoke Verification**, and **Deep System Documentation, Mermaid/Draw.io Diagrams & PowerPoint (`.pptx`) Decks**.

---

## Architecture Overview

```mermaid
flowchart TD
    User["Developer Prompt"] --> Rules["AGENTS.md (Always-On C# / VB.NET Constitution)"]
    Rules --> Orch["@orchestrator.md + Resolve-Pods.ps1 (routing.json)"]
    Orch --> Design["01-16 Specialist Pods (.skills/)"]
    Design --> Hooks["Lifecycle Hooks (.agents/hooks.json)"]
    Hooks --> Scanners["Post-Edit Domain Scanners & Pre-Commit Secret Guard"]
    Scanners --> Gate["Build, Roslyn Analyzers, Deploy Smoke & Pod Self-Tests"]
    Gate --> Audit["Read-Only Agents (security-auditor & architecture-analyst)"]
    Orch -.-> MCP["Microsoft Learn MCP Server (Live .NET Docs)"]
```

---

## Quick Start

### 1. Plan & Build Using `@orchestrator.md`
Mention `@orchestrator.md` first in any prompt:

> **Step 1 (Plan first):**
> `Plan a multi-branch Inventory & POS feature across our VB.NET WinForms client and ASP.NET Core 9 Web API using @orchestrator.md. Wait for my approval before writing code.`
>
> **Step 2 (Execute, Test & Audit):**
> `Approved — proceed using @orchestrator.md.`

### 2. Use a Single Specialist Pod Directly (Low Token Usage)
For focused single-domain work, mention one pod directly:
- `@[.skills/winforms-desktop-agent/SKILL.md]` — WinForms/WPF Designer safety, MVP/MVVM, High-DPI, GDI+
- `@[.skills/ui-designer-agent/SKILL.md]` — Fluent 2 / Material 3 tokens, dark mode, WCAG contrast, interactive prototypes
- `@[.skills/docs-architecture-presenter/SKILL.md]` — Deep `.NET` system map, Mermaid/Draw.io flowcharts, `.pptx` PowerPoint & HTML decks
- `@[.skills/deployment-infra-agent/SKILL.md]` — Cloud IaC (Azure/K8s/Bicep/Terraform), Linux `systemd`/Nginx, IIS Blue-Green, Windows Services & smoke verification
- `@[.skills/vbnet-csharp-modernizer/SKILL.md]` — VB.NET `Option Strict`, C# <-> VB interop, `.NET Fx 4.x` upgrades
- `@[.skills/security-auditor-agent/SKILL.md]` — Strict read-only OWASP / SQLi / secret audit

### 3. Zero-Token CLI, Independent Local Bot & Local MCP Server (Save 65–100% Tokens!)

#### A. Zero-Token Deterministic CLI (`0` LLM Tokens, `\$0` Cost)
Run audits, system extraction, Mermaid/Draw.io/PowerPoint generation, and smoke tests **without calling any LLM**:
```powershell
# Unified 12-scanner static audit across any C# / VB.NET repo (0 tokens!)
powershell -ExecutionPolicy Bypass -File .\Invoke-DotNetCrew.ps1 audit -Path "D:\Projects\MyERP" -Format Markdown

# Generate system-map.json + Mermaid + Draw.io + PowerPoint (.pptx) + HTML deck (0 tokens!)
powershell -ExecutionPolicy Bypass -File .\Invoke-DotNetCrew.ps1 docs -Path "D:\Projects\MyERP" -OutDir ".\out" -Title "MyERP Architecture"

# Post-deploy health/TLS smoke verification (0 tokens!)
powershell -ExecutionPolicy Bypass -File .\Invoke-DotNetCrew.ps1 smoke -BaseUrl "https://api.example.com" -DryRun
```

#### B. Independent Local `.NET 9` Bot (`\$0` Cloud Cost via Offline Ollama / LM Studio)
Run DotNetCrew completely independently from any paid IDE using local models (`qwen2.5-coder:7b` or `3b` via Ollama/LM Studio) or any OpenAI-compatible API:
```powershell
# Zero-token audit first -> targeted fixes using free local Ollama (Lite Mode ~1.4k system tokens)
dotnet run --project tools/DotNetCrew.Bot -- fix --path "D:\Projects\MyERP" --model qwen2.5-coder:7b

# Interactive local REPL chat with built-in /audit and /inspect zero-token commands
dotnet run --project tools/DotNetCrew.Bot -- chat --path "D:\Projects\MyERP"
```

#### C. Local C# Stdio MCP Server (`tools/DotNetCrew.Mcp`)
Connect any MCP-capable IDE (Antigravity, Claude Code, Cursor, VS Code) to `tools/DotNetCrew.Mcp` using `.skills/_shared/templates/mcp_dotnetcrew_local.json` so cloud models receive compact 200-token scanner JSON instead of burning tens of thousands of tokens reading raw source files.

### 4. Install Globally or Copy Into Any `.NET` Repo
Use the included installer (supports `-DryRun` to preview and protects any existing `AGENTS.md` unless `-Force` is passed):

```powershell
# Register globally as an Antigravity plugin (~/.gemini/config/plugins/dotnet-crew)
powershell -ExecutionPolicy Bypass -File .\Install-DotNetCrew.ps1 -Mode Global

# Preview a self-contained install into a specific .NET repository
powershell -ExecutionPolicy Bypass -File .\Install-DotNetCrew.ps1 -Mode Repo -TargetRepo "D:\Projects\MyERP" -DryRun

# Copy self-contained into a specific .NET repository
powershell -ExecutionPolicy Bypass -File .\Install-DotNetCrew.ps1 -Mode Repo -TargetRepo "D:\Projects\MyERP"
```

---

## Architecture & Guardrail Layers

1. **Always-On Constitution (`AGENTS.md`)** — Core C# & VB.NET invariants (`Option Strict On`, Designer purity, `CancellationToken`, parameterized SQL, zero startup `Database.Migrate()`).
2. **Single-Source Routing (`.skills/_shared/routing.json` + `Resolve-Pods.ps1`)** — Deterministic pod assignment shared by `orchestrator.md` and CI regression tests.
3. **Lifecycle Hooks (`.agents/hooks.json`)** — Automatic guardrails:
   - `PostToolUse` (`edit_file|write_file`): runs the matching fast domain scanner on edited `.vb`, `*.Designer.*`, `.cshtml`/`.razor`, `.xaml`/`.axaml`, and `.cs` data files.
   - `PreToolUse` (`run_command`): blocks `git commit` / `git push` if staged changes contain secret patterns (uses `gitleaks` when installed, with a built-in regex scanner fallback).
   - `Stop`: reminds the agent to run `Invoke-DotNetQualityGate.ps1` if `.cs`/`.vb` files changed without a build check (bounded by `continuationActive`).
4. **Compiler-Level Analyzers (`Invoke-AnalyzerGate.ps1` + `Directory.Build.props.analyzers`)** — Runs `Microsoft.CodeAnalysis.NetAnalyzers` (`CA2100`, `CA3xxx`, `CA5xxx`), `Microsoft.VisualStudio.Threading.Analyzers` (`VSTHRD002`, `VSTHRD100`), `SonarAnalyzer.CSharp`, and `SonarAnalyzer.VisualBasic` with compact JSON reporting.
5. **Tool-Enforced Read-Only Subagents (`agents/security-auditor.md` & `agents/architecture-analyst.md`)** — Restricted to `[read_file, search_web]` so security audits and deep system reverse-engineering physically cannot mutate application source files.
6. **Per-Task Blackboards & Governed Memory** — Isolated `.skills/_shared/blackboard/<yyyyMMdd-slug>/` folders prevent cross-task collisions; rules stay concise (`<= 120 lines`) and audited by `Compact-SkillMemory.py`.
7. **Live Documentation via MCP (`mcp_config.json`)** — Connects the free official **Microsoft Learn MCP Server** (`https://learn.microsoft.com/api/mcp`) so agents query up-to-date `.NET` docs and code samples instead of relying on stale package versions.

---

## Specialist Pods (`.skills/`)

| # | Pod | Domain Focus |
| :- | :--- | :--- |
| 01 | `dotnet-orchestrator` | Systems architecture, ADRs, vertical slicing, multi-agent `run_workflow` pipelines |
| 02 | `vbnet-csharp-modernizer` | VB.NET `Option Strict`, C# <-> VB interop, COM wrappers, `.NET Fx 4.x` -> `.NET 8/9/10` |
| 03 | `backend-dotnet-agent` | ASP.NET Core Web API, Minimal API, MVC Controllers, SignalR, gRPC, Console & Windows Services |
| 04 | `winforms-desktop-agent` | WinForms (C# & VB.NET), WPF, Designer safety, Passive-View MVP / MVVM, High-DPI, GDI+ |
| 05 | `web-frontend-agent` | Razor MVC Views, Tag Helpers, Blazor (SSR/Server/WASM/Auto), Tailwind/Bootstrap, UI `scratch/` |
| 06 | `data-persistence-agent` | Hybrid EF Core + Dapper, parameterized ADO.NET (`SqlCommand`/`DataTable`), SQL tuning & migrations |
| 07 | `debugger-diagnostics-agent` | Deadlocks, `SynchronizationContext`, GDI+/memory leaks, binding redirects, IIS `500.30` |
| 08 | `qa-testing-agent` | `xUnit`, `NUnit`, `MSTest` (C# & VB.NET), `WebApplicationFactory`, `Testcontainers`, Playwright |
| 09 | `security-auditor-agent` | Read-only OWASP `.NET` AppSec, SQLi, XSS/CSRF, IDOR, secret leaks, NuGet CVEs |
| 10 | `devops-release-agent` | `Directory.Build.props`, GitHub Actions/AzDO, IIS/Docker, ClickOnce/MSIX/Velopack, Migration Bundles |
| 11 | `reporting-printing-agent` | RDLC/ReportViewer, Crystal Reports, FastReport, QuestPDF, ClosedXML/EPPlus, WinForms printing |
| 12 | `performance-profiler-agent` | BenchmarkDotNet, `dotnet-trace`/`dotnet-counters`, allocations/`Span<T>`, EF SQL plans, UI paint perf |
| 13 | `ai-integration-agent` | `Microsoft.Extensions.AI`, Semantic Kernel / Agent Framework, Ollama local models, MCP C# SDK |
| 14 | `ui-designer-agent` | Cross-framework UI/UX design systems, W3C DTCG tokens, Fluent 2 / Material 3, dark mode, WCAG, WinUI 3/MAUI/Avalonia/Blazor |
| 15 | `docs-architecture-presenter` | Deep `.NET` system extraction (`system-map.json`), `ARCHITECTURE.md`, Mermaid C4/flowcharts/ERDs, editable `.drawio` diagrams, PowerPoint (`.pptx`) & interactive HTML decks |
| 16 | `deployment-infra-agent` | Live cloud & server deployment (Azure/AWS/K8s/Bicep/Terraform, Linux `systemd`/Nginx/Docker Compose, Windows Server IIS Blue-Green & Windows Services), DB backup + rollout, post-deploy smoke tests & rollback |

---

## Verified Benchmark Impact

Controlled A/B evaluations (3 runs per scenario) show consistent pass-rate gains and near-zero variance with DotNetCrew active. See [docs/benchmarks.md](docs/benchmarks.md) for full details.

| Evaluation Suite | With DotNetCrew | Without Skills | Lift |
| :--- | :---: | :---: | :---: |
| Core .NET Suite (VB.NET WinForms, Hybrid EF/Dapper, Deadlock Triage) | **100% ± 0%** | 60% ± 35% | **+40%** |
| Compile-Strict & AI/Perf Suite (VB.NET `Option Strict`, C# MCP/Perf) | **95% ± 10%** | 80% ± 23% | **+15%** |
| UI Designer Suite (WinForms `.NET 10` Dark Mode, WPF `.NET 9`, Blazor + Avalonia) | **100% ± 0%** | 40% ± 0% | **+60%** |

---

## Tool & IDE Compatibility

| Environment | Support Level | How to Use |
| :--- | :---: | :--- |
| **Antigravity** | Full (Plugin, Hooks, Read-Only Subagent, MCP, `run_workflow`) | `Install-DotNetCrew.ps1 -Mode Global` or `-Mode Repo` |
| **Claude Code / Cursor / Codex / GitHub Copilot** | High (`AGENTS.md`, `@orchestrator.md`, `.skills/*/SKILL.md`, CLI scanners) | `Install-DotNetCrew.ps1 -Mode Repo -TargetRepo <path>` |

---

## Continuous Validation (CI)

Every push to `main` and every pull request runs [.github/workflows/validate-skills.yml](.github/workflows/validate-skills.yml) on `windows-latest` with least-privilege `contents: read` permissions:
1. `Validate-SkillFrontmatter.py --skills-root .skills` across all 16 pods
2. `Compact-SkillMemory.py` memory budget, near-duplicate & schema checks
3. Every pod's deterministic `testing/Run-PodSelfTest.ps1` (16/16 pods, including `.pptx`/`.drawio`/Mermaid generation and deployment manifest/smoke tests)
4. `Test-RepoIntegrity.ps1` — 16-pod `Resolve-Pods.ps1` routing regression, `.skills/` <-> `routing.json` <-> `orchestrator.md` <-> `README.md` parity, frontmatter token-budget guard, hardcoded local-path guard, `Invoke-DotNetCrew.ps1` smoke test, and `Install-DotNetCrew.ps1 -Mode Repo` smoke test
5. `dotnet build` & `dotnet test` on `tools/DotNetCrew.sln` (`.NET 9` Core, Standalone Bot, C# MCP Server, and `xUnit` suite)
6. `Test-StagedSecrets.ps1 -ScanRepo` secret scan across tracked files

---

## Security & Contributing

- **Security & Hook Transparency:** Review [SECURITY.md](SECURITY.md) for a full audit table of what every hook, scanner, and MCP endpoint accesses, plus private vulnerability reporting instructions.
- **Contributing:** See [CONTRIBUTING.md](CONTRIBUTING.md) and [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) for pod authoring standards and local verification commands.
- **Release History:** See [CHANGELOG.md](CHANGELOG.md).

---

## License

Licensed under the **Apache License, Version 2.0**. See [LICENSE](LICENSE) and [NOTICE](NOTICE) for full terms.
