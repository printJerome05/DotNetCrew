# Global Cross-Pod Architectural Lessons (`global-lessons.md`)

Curated cross-cutting invariants shared across all 10 `.skills/` pods. Keep concise (`<= 100 lines`).

- Always run `.skills/_shared/scripts/Inspect-DotNetSolution.ps1` (or read cached `solution-profile.json`) before choosing `dotnet` CLI vs `MSBuild.exe` or selecting C#/VB.NET language features.
- In mixed C# + VB.NET solutions, keep public cross-project interfaces `CLSCompliant` (avoid differing only by case, unsigned integer public surface when consumed by older VB, or C#-only ref-struct signatures on shared boundaries).
- Keep all exploratory prototypes, UI mockups, SQL dry-runs, and crash repros inside `.skills/<pod>/scratch/` so application source trees stay clean.
- Never let a code-authoring pod sign off on its own security posture; run `security-auditor-agent` in read-only mode on non-trivial diffs.
