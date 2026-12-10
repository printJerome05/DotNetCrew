# AGENTS.md — Always-On C# & VB.NET Engineering Constitution

These foundational rules apply across every C# and VB.NET task in this workspace. Detailed playbooks, deep framework manuals, sandboxes, test harnesses, and continual-learning memories live inside `.skills/` and are coordinated via `@orchestrator.md`.

## 1. Solution Reconnaissance Before Code Edits
- Inspect `.sln`, `.slnx`, `.csproj`, `.vbproj`, `Directory.Build.props`, `packages.config`, and `App.config`/`Web.config` before writing code (use `.skills/_shared/scripts/Inspect-DotNetSolution.ps1` when available).
- Distinguish **SDK-style Modern .NET (`net8.0` / `net9.0` / `net10.0`)** built via `dotnet` CLI from **Legacy `.NET Framework 4.x` (`net472` / `net48`)** built via `MSBuild.exe` and tested via `vstest.console.exe`. Never inject APIs or NuGet packages incompatible with the target framework moniker (TFM).

## 2. Polyglot C# & VB.NET Parity
- **VB.NET Invariants:** Enforce `Option Strict On`, `Option Explicit On`, and `Option Infer On` unless an explicit COM late-binding wrapper isolates `Option Strict Off` into a dedicated partial/helper file. Respect VB semantics (`Nothing` as default value-type initializer vs reference null, `Is` / `IsNot` reference checks, `AndAlso` / `OrElse` short-circuiting, `WithEvents` / `Handles` wiring, and `Async Function ... As Task` instead of `Async Sub` outside top-level UI event handlers).
- **C# Invariants:** Respect project `<LangVersion>` and `<Nullable>` context. Propagate `CancellationToken` through async I/O chains, avoid sync-over-async (`.Result`, `.Wait()`, `.GetAwaiter().GetResult()`), and dispose `IDisposable` / `IAsyncDisposable` deterministically.

## 3. Desktop & Web UI Integrity
- **WinForms Designer Protection:** Keep `InitializeComponent()` inside `*.Designer.cs` and `*.Designer.vb` strictly limited to Visual Studio Designer-serializable statements. Never place conditionals, loops, service calls, or database queries inside `InitializeComponent()`. Keep `.Designer.*` and `.resx` pairs synchronized.
- **UI Thread & Resource Discipline:** Never block the WinForms/WPF UI `SynchronizationContext`; marshal cross-thread updates safely and dispose GDI+ handles (`Font`, `Pen`, `Brush`, `Bitmap`, `Graphics`).
- **Web Frontend Security & Craft:** Maintain anti-forgery protection on mutating MVC/Razor endpoints, encode untrusted output, and prototype complex visual layouts in `.skills/web-frontend-agent/scratch/` before touching production views.

## 4. Data, Security & Production Safety
- Parameterize 100% of SQL queries across EF Core, Dapper, and ADO.NET (`SqlCommand.Parameters`). Never concatenate user input into SQL strings.
- Never hardcode production secrets, passwords, or API keys in source files; flag exposed credentials during review.
- Never run `Database.Migrate()` automatically inside multi-instance production web startup paths; prefer idempotent migration scripts or EF Core migration bundles.

## 5. Workspace Hygiene & Continual Learning
- Keep temporary experiments, UI mockups, SQL dry-runs, and crash repros inside each pod's `.skills/<pod-name>/scratch/` directory—never clutter application folders.
- When invoked via `@orchestrator.md` or any `.skills/<pod-name>/SKILL.md`, load `<pod-name>/memory/distilled-rules.md` at start and distill genuinely new insights after completion while keeping `distilled-rules.md` under 120 lines.
