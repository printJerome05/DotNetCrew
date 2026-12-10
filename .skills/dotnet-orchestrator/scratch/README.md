# `dotnet-orchestrator` Scratch Sandbox (`./scratch/`)

This directory is the private working sandbox for **Pod 01 (`dotnet-orchestrator`)**.

## What Belongs Here
- **Dependency DAG Drafts:** Mermaid graphs ordering project references and wave execution plans before writing `../_shared/blackboard/02-plan.md`.
- **Architecture Trade-Off Tables:** Side-by-side evaluations (e.g., Vertical Slice vs Clean Architecture, WinForms MVP vs MVVM, multi-targeting `net48;net8.0` vs API boundary) prior to finalizing an ADR.
- **Sequence & State Diagrams:** Complex multi-service, outbox, or optimistic-concurrency sequence drafts.
- **Custom Workflow Staging:** Customized `run_workflow` scripts or JSON `Args` payloads tailored to a one-off repository migration.

## Hygiene Rules
1. Never store temporary planning artifacts in the user's application root or project folders.
2. Promote finalized cross-pod contracts to `../_shared/blackboard/03-contracts.md` and permanent architectural lessons to `../memory/distilled-rules.md`.
3. Clean up obsolete scratch files once an orchestration session completes.
