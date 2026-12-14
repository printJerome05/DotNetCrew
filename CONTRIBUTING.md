# Contributing to DotNetCrew

Thank you for helping strengthen **DotNetCrew** for the C# and VB.NET engineering community!

---

## Development Setup

1. Fork and clone the repository:
   ```powershell
   git clone https://github.com/printJerome05/DotNetCrew.git
   cd DotNetCrew
   ```
2. Prerequisites:
   - **Windows PowerShell 5.1+** or **PowerShell 7+**
   - **Python 3.10+** with `PyYAML` (`python -m pip install pyyaml`)
   - **Git**

---

## Contribution Guidelines

### Adding or Updating a Specialist Pod
Every pod under `.skills/<pod-name>/` must follow the standard layout:
- `SKILL.md` — Valid YAML frontmatter (`name` must match the folder name in kebab-case, `description` <= 1024 chars without `<` or `>`).
- `memory/distilled-rules.md` — Atomic, actionable rules kept **<= 120 lines**.
- `memory/episodic-log.jsonl` — Compact JSONL log of lessons.
- `testing/Run-PodSelfTest.ps1` — Deterministic offline self-test verifying both intentional bad fixtures (caught) and clean fixtures (0 findings).
- `scratch/README.md` — Documents scratchpad isolation (never commit throwaway scratch artifacts).

When adding a new pod, also update:
1. `.skills/_shared/routing.json` (trigger patterns & role)
2. `.skills/_shared/scripts/Test-RepoIntegrity.ps1` (add a routing regression test prompt)
3. `orchestrator.md` (Section 2 Assignment Matrix)
4. `README.md` (Specialist Pods table)

### Portability & Privacy Rules
- **Never** hardcode local machine paths (e.g., `C:\Users\<name>\...` or `/Users/<name>/...`). Always use repo-relative paths.
- **Never** commit real credentials, tokens, connection strings, or local `solution-profile.json` / `*-workspace/` dumps.

---

## Mandatory Local Verification Before Opening a PR

Run the exact same validation suite executed by GitHub Actions:

```powershell
# 1. Validate SKILL.md frontmatter across all pods
python ".skills/_shared/scripts/Validate-SkillFrontmatter.py" --skills-root ".skills"

# 2. Audit pod memory budgets & schemas
python ".skills/_shared/scripts/Compact-SkillMemory.py" --skills-root ".skills"

# 3. Run every pod's deterministic self-test
Get-ChildItem -LiteralPath ".skills" -Directory |
  Where-Object { $_.Name -ne "_shared" } |
  ForEach-Object {
    powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $_.FullName "testing/Run-PodSelfTest.ps1")
    if ($LASTEXITCODE -ne 0) { throw "Failed: $($_.Name)" }
  }

# 4. Run routing regression, doc parity, portability & installer smoke checks
powershell -NoProfile -ExecutionPolicy Bypass -File ".skills/_shared/scripts/Test-RepoIntegrity.ps1"

# 5. Run secret scanner across tracked files
powershell -NoProfile -ExecutionPolicy Bypass -File ".skills/_shared/scripts/Test-StagedSecrets.ps1" -ScanRepo
```

---

## Licensing of Contributions

By submitting a pull request to DotNetCrew, you agree that your contributions will be licensed under the **Apache License, Version 2.0** (see [LICENSE](LICENSE) Section 5).
