# `devops-release-agent` — Distilled Rules (<= 120 Lines)

## Build & MSBuild Governance Invariants
- In polyglot `Directory.Build.props`, condition C#-only settings (`<Nullable>enable</Nullable>`, `<ImplicitUsings>enable</ImplicitUsings>`) on `'$(MSBuildProjectExtension)' == '.csproj'` and VB.NET strictness (`<OptionStrict>On</OptionStrict>`, `<OptionExplicit>On</OptionExplicit>`, `<OptionInfer>On</OptionInfer>`) on `'$(MSBuildProjectExtension)' == '.vbproj'`.
- Gate `<ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>` strictly on CI environment variables (`GITHUB_ACTIONS`, `TF_BUILD`, `CI`) so local Visual Studio F5 source-stepping paths keep working.
- Never strip symbols with `<DebugType>none</DebugType>` or `<DebugSymbols>false</DebugSymbols>` in Release builds; emit `portable` (or `embedded`) PDBs and stamp Git SHA into `SourceRevisionId`.
- Build legacy non-SDK `.NET Framework 4.x` (`net472`/`net48`) projects on Windows CI runners via `nuget.exe restore` + Visual Studio `MSBuild.exe /nr:false` and execute tests via `vstest.console.exe`.

## Desktop Packaging & Installer Invariants (WinForms & WPF)
- **Never** enable `<PublishTrimmed>true</PublishTrimmed>` on WinForms or WPF projects (`REL001`): ILLink trimming deletes reflection metadata required by `DataBindings`, `DataGridView`, XAML `{Binding}`, and `.resx` lookups. Use `<PublishReadyToRun>true</PublishReadyToRun>` and Velopack/MSIX delta updates instead.
- Lock `<PlatformTarget>x86</PlatformTarget>` / `win-x86` whenever a desktop app loads 32-bit COM/ActiveX controls, 32-bit Office interop, or 32-bit `Jet`/`ACE.OLEDB` drivers.
- Under MSIX packaging, `Program Files\WindowsApps` is immutable: ensure mutable settings/logs write to `%LOCALAPPDATA%`, never `Application.StartupPath`.
- Sign all production `.exe`, `.dll`, MSI/MSIX, Velopack, and ClickOnce manifests with a valid SHA-256 Authenticode certificate + RFC 3161 timestamp server.

## Zero-Downtime Web, Container & Database Rollout Invariants
- **Never** call `Database.Migrate()` or `MigrateAsync()` inside `Program.cs`/`Startup.cs` (`REL002`); generate a self-contained **EF Core Migration Bundle** (`dotnet ef migrations bundle`) or `--idempotent` SQL script and execute it as a gated pre-traffic CD step using **Expand-and-Contract** schema evolution.
- On IIS (`AspNetCoreModuleV2`), enforce **one `InProcess` app per dedicated Application Pool** (`No Managed Code`) to prevent HTTP `500.35`, and swap binaries cleanly using `app_offline.htm`.
- Separate `/health/live` (process-only, zero DB checks) from `/health/ready` (SQL/critical dependencies) so transient DB blips do not cause container restart storms.
