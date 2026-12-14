# Changelog

All notable changes to **DotNetCrew** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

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
