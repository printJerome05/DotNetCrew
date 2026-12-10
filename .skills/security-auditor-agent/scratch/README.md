# `security-auditor-agent` Private Scratch Workspace

This directory is the **isolated working sandbox** for `security-auditor-agent`.

## Permitted Uses
- Draft STRIDE threat models and trust-boundary diagrams (`threat-model-<feature>.md`).
- Store raw JSON outputs from `../scripts/Invoke-DotNetSecurityScan.ps1` during triage (`scan-results.json`).
- Trace multi-file taint flows (Source -> Sanitizer -> Sink) across controllers, presenters, and repositories.
- Draft standalone security audit reports using `../assets/security-audit-report-template.md` before posting executive summaries to `../../_shared/blackboard/04-reviews.md`.

## Strict Read-Only Boundary Reminder
`security-auditor-agent` **never edits application source or configuration files**. Temporary audit notes stay in `./scratch/`, team gate reviews go to `../../_shared/blackboard/04-reviews.md`, and durable security lessons go to `../memory/`. Clean up stale scratch files once an audit is finalized.
