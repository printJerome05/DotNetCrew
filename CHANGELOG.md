# Changelog

All notable changes to **DotNetCrew** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.2.0] - 2026-12-14

### Added
- **Tier 1 Zero-Token Deterministic CLI ([Invoke-DotNetCrew.ps1](Invoke-DotNetCrew.ps1)):** Execute `route`, `inspect`, `docs` (Mermaid + `.drawio` + `.pptx` + HTML), `audit` (unified 12-scanner report), and `smoke` with **0 LLM tokens** and **\$0 API cost**.
- **Tier 2 Independent `.NET 9` Local Bot (`tools/DotNetCrew.Bot` + `tools/DotNetCrew.Core`):** Standalone C# agent built on `Microsoft.Extensions.AI` (`IChatClient`) targeting free offline **Ollama** (`http://localhost:11434/v1`), **LM Studio**, or any OpenAI-compatible API, with Lite Mode rules-only prompt injection, workspace-contained read-only tools, hard `MaxToolIterations` cap, and `xUnit` test coverage (`tools/DotNetCrew.Tests`).
- **Tier 3 Local C# Stdio MCP Server (`tools/DotNetCrew.Mcp`):** Official `ModelContextProtocol` C# SDK server (stderr-only logging) exposing `dotnetcrew_route`, `dotnetcrew_inspect`, `dotnetcrew_audit`, `dotnetcrew_generate_docs`, and `dotnetcrew_smoke_test` plus config template `.skills/_shared/templates/mcp_dotnetcrew_local.json`.
- **Cloud Token-Saver Optimizations:** Compressed all 16 `SKILL.md` frontmatters (~48% smaller baseline every turn), added **Mode 0 (Zero-Token CLI)** and **Mode 1-Lite (Rules-Only)** to `orchestrator.md`, and added an automated frontmatter token-budget gate in `Test-RepoIntegrity.ps1`.

### Changed
- Upgraded `.github/workflows/validate-skills.yml` to build and test `tools/DotNetCrew.sln` on `.NET 9` in CI.
- Updated `Install-DotNetCrew.ps1 -Mode Repo` to copy `Invoke-DotNetCrew.ps1` into target repositories.

## [2.1.0] - 2026-12-14

### Added
- **Pod 15 (`docs-architecture-presenter`):** Deep `.NET` system reverse-engineering (`Extract-DotNetSystemMap.ps1`), Mermaid + editable `.drawio` XML generator (`New-ArchitectureDiagrams.ps1`), native widescreen PowerPoint (`.pptx`) + zero-dependency interactive HTML presentation builder (`Build-ArchitectureDeck.py`), and architecture handbook templates.
- **Pod 16 (`deployment-infra-agent`):** Live cloud & on-premise server deployment playbooks (Azure App Service/ACA/AKS, Bicep/Terraform, Linux `systemd`/Nginx/Docker Compose, Windows Server IIS Blue-Green, Windows Services `sc.exe`/gMSA), static deployment manifest auditor (`Test-DeploymentManifests.ps1`), and automated post-deploy smoke verification gate (`Invoke-PostDeploySmokeTest.ps1`).
- **Read-Only Architecture Analyst (`agents/architecture-analyst.md`):** Tool-enforced `[read_file, search_web]` subagent profile for safe deep codebase analysis.

### Changed
- Synced `dotnet-orchestrator/SKILL.md`, `orchestrator.md`, `routing.json`, `README.md`, `plugin.json`, `Install-DotNetCrew.ps1`, and `Test-RepoIntegrity.ps1` across all **16 specialist pods** and all `agents/*.md` profiles.
- Updated `.github/workflows/validate-skills.yml` to install `python-pptx` so CI verifies native PowerPoint `.pptx` generation end-to-end.

## [2.0.0] - 2026-12-14

### Added
- **14 Specialist Skill-Agent Pods** covering full-lifecycle C# & VB.NET engineering across `.NET Framework 4.x` and `.NET 8/9/10+`, including `ui-designer-agent`, `reporting-printing-agent`, `performance-profiler-agent`, and `ai-integration-agent`.
- **Apache License 2.0** (`LICENSE` + `NOTICE`) and SPDX-clean single-license architecture with native frontmatter validator (`.skills/_shared/scripts/Validate-SkillFrontmatter.py`).
- **Deterministic Guardrail Layer:**
  - Lifecycle hooks (`.agents/hooks.json`) for secret blocking (`PreToolUse`), domain scanning including `.xaml`/`.axaml` (`PostToolUse`), and build-check reminders (`Stop`).
  - Tool-enforced read-only security auditor (`agents/security-auditor.md`).
  - Single-source pod router (`.skills/_shared/routing.json` + `Resolve-Pods.ps1`).
  - Repository integrity & regression gate (`Test-RepoIntegrity.ps1`) verifying pod/doc parity, 14-pod routing, zero hardcoded machine paths, and installer smoke tests.
- **Hardened Installer (`Install-DotNetCrew.ps1`):** Global Antigravity plugin installation (`-Mode Global`) and self-contained repository setup (`-Mode Repo`) with `-DryRun`, `-Force`, and non-destructive `AGENTS.md` protection.
- **GitHub Community & CI Standards:** `SECURITY.md`, `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `.gitattributes`, `.github/dependabot.yml`, Issue/PR templates, and `docs/benchmarks.md`.

### Changed
- Removed vendored third-party `.skills/skill-creator/` bundle in favor of a self-owned validator.
- Untracked bulky local evaluation workspaces (`*-workspace/`) and machine-specific `solution-profile.json`, replacing with `solution-profile.template.json` and concise benchmark summaries in `docs/benchmarks.md`.
- Synchronized `README.md`, `orchestrator.md`, `plugin.json`, and `routing.json` across all 14 pods.
