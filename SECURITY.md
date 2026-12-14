# Security Policy

## Supported Versions

| Version | Supported |
| :--- | :---: |
| `2.x` (`main`) | Yes |
| `< 2.0` | No |

---

## Reporting a Vulnerability

If you discover a security vulnerability in DotNetCrew—such as a command-injection risk in a PowerShell hook/scanner, an unsafe default in a template, or a bypass in `Test-StagedSecrets.ps1`—please **do not** open a public issue.

Instead, report it privately via **GitHub Security Advisories**:
1. Navigate to `https://github.com/printJerome05/DotNetCrew/security/advisories/new`.
2. Include the affected file path, reproduction steps, and potential impact.
3. We aim to acknowledge reports within **72 hours** and release a fix promptly once confirmed.

---

## Transparency: What DotNetCrew Hooks, Scanners & MCP Servers Access

Because DotNetCrew includes executable PowerShell/Python guardrails and an MCP server configuration, we document every runtime boundary explicitly so security teams can audit it before installation:

| Component | Trigger | Network Access | File Writes | What It Does |
| :--- | :--- | :---: | :---: | :--- |
| `Invoke-PreToolSecretGuard.ps1` | Before `run_command` containing `git commit` or `git push` | None | None | Runs `Test-StagedSecrets.ps1` (uses local `gitleaks` if installed, or built-in regex) on staged files and blocks the commit/push if secrets are detected. |
| `Invoke-PostEditScanner.ps1` | After `edit_file` / `write_file` on `.cs`, `.vb`, `*.Designer.*`, `.cshtml`, `.razor`, `.xaml`, `.axaml` | None | None | Runs the corresponding read-only static scanner on the edited file and appends compact findings to the agent's context. Skips `.skills/`, `.agents/`, `*-workspace/`, `bin/`, and `obj/`. |
| `Invoke-StopBuildCheck.ps1` | When an agent turn finishes with uncommitted `.cs`/`.vb` edits | None | None | Reads local `git status --porcelain` and reminds the agent to run a build/analyzer gate if none ran recently (bounded by `continuationActive`). |
| `agents/security-auditor.md` | Invoked for AppSec audits | Search only (`search_web`) | **Blocked by tool grant** | Restricted to `[read_file, search_web]` so it cannot edit source files or run shell commands. |
| `mcp_config.json` | Optional MCP integration | HTTPS to `https://learn.microsoft.com/api/mcp` | None | Connects only to Microsoft's official public Learn MCP endpoint for up-to-date `.NET` documentation lookup. No repository code or secrets are uploaded by the config. |
| `Invoke-DotNetCrew.ps1` | Manual / CI / Bot / MCP | Optional (`smoke` only) | Output file/dir when specified | Zero-token deterministic runner executing DotNetCrew's read-only scanners, diagrammers, and deck builders locally. |
| `tools/DotNetCrew.Bot` | Standalone CLI (`ask`/`chat`/`fix`) | Localhost (`http://localhost:11434/v1`) by default | None (read-only tools) | Independent `.NET 9` bot using `Microsoft.Extensions.AI`. Reads optional `DOTNETCREW_API_KEY` from environment only, enforces workspace path containment, and caps tool loops at `MaxToolIterations`. |
| `tools/DotNetCrew.Mcp` | Local stdio MCP server | None (except `smoke` when invoked) | Output dir for `generate_docs` only | Official `ModelContextProtocol` C# SDK server routing all logs to `stderr` so `stdout` carries only JSON-RPC frames. |

All hook scripts and scanners are plain-text PowerShell/Python files in `.skills/` that you can inspect before running `Install-DotNetCrew.ps1` (including with `-DryRun`).
