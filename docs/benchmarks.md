# DotNetCrew Evaluation Benchmarks

Controlled A/B evaluations comparing identical `.NET` engineering tasks **with DotNetCrew skills active** vs. **without skills** (3 independent runs per scenario, graded against deterministic static scanners, compiler checks, and acceptance rubrics).

---

## Summary Across Evaluation Suites

| Suite | Scenarios Covered | Pass Rate (With Skill) | Pass Rate (Without Skill) | Pass-Rate Lift |
| :--- | :--- | :---: | :---: | :---: |
| **Core .NET Suite (Iteration 1)** | VB.NET WinForms refactor, ASP.NET Core hybrid EF/Dapper data layer, WinForms UI deadlock & GDI+ leak triage | **100% ± 0%** | 60% ± 35% | **+40%** |
| **Compile-Strict & AI/Perf Suite (Iteration 2)** | VB.NET WinForms `Option Strict` compile verification, C# MCP server & zero-alloc perf compile verification | **95% ± 10%** | 80% ± 23% | **+15%** |
| **UI Designer Suite (Iteration 1)** | WinForms `.NET 10` Fluent 2 Dark Mode, WPF `.NET 9` Fluent `ThemeMode`, Blazor + Avalonia unified DTCG design tokens | **100% ± 0%** | 40% ± 0% | **+60%** |

---

## Key Quality Differentiators Observed

1. **Zero WinForms Designer & GDI+ Regressions:** Runs with `winforms-desktop-agent` and `vbnet-csharp-modernizer` produced `0` `Test-WinFormsDesignerSafety.ps1` issues and deterministic `Font`/`Brush`/`Pen` disposal, whereas baseline runs leaked Designer-unsafe code and GDI+ handles.
2. **Deterministic UI Design Conformance:** Runs with `ui-designer-agent` passed 100% of WCAG contrast gates, generated synchronized DTCG token artifacts across Light/Dark/High-Contrast themes, and avoided runtime allocations inside paint/formatting callbacks.
3. **Predictable Variance:** With-skill runs collapsed run-to-run pass-rate standard deviation from `±35%` to `±0%` on core architecture/refactoring scenarios.

---

## Reproducing Deterministic Pod Self-Tests Locally

Every specialist pod ships with a fast, offline, deterministic self-test (`testing/Run-PodSelfTest.ps1`) executed automatically in CI on every push and pull request:

```powershell
Get-ChildItem -LiteralPath ".skills" -Directory |
  Where-Object { $_.Name -ne "_shared" } |
  ForEach-Object {
    $test = Join-Path $_.FullName "testing/Run-PodSelfTest.ps1"
    if (Test-Path $test) {
      powershell -NoProfile -ExecutionPolicy Bypass -File $test
    }
  }
```
