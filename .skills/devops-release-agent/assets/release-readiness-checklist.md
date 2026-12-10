# .NET Production Release Readiness & Rollback Sign-Off Checklist

- **Solution / Component:** `<App.sln / Project Name>`
- **Release Version & Git SHA:** `<vX.Y.Z (commit abc1234)>`
- **Target Hosting / Distribution:** `<IIS InProcess | Linux Docker K8s | Velopack | ClickOnce | MSIX | WiX MSI>`
- **Automated `Test-ReleaseReadiness.ps1` Score:** `<100 / 100>` (`<READY | READY WITH WARNINGS | BLOCKED>`)

---

## 1. Build & Packaging Integrity
- [ ] **Immutable CI Artifact:** Built once in Release configuration with `<Deterministic>true</Deterministic>` and `<ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>` (CI-gated).
- [ ] **Polyglot Strictness:** VB.NET projects enforce `Option Strict On`, `Option Explicit On`, `Option Infer On`; C# projects compile cleanly with zero warnings/errors.
- [ ] **Symbols & SourceLink:** `<DebugType>portable</DebugType>` (or `embedded`) enabled—no `<DebugType>none</DebugType>`; `SourceRevisionId` stamped in `AssemblyInformationalVersion`.
- [ ] **Dependency Vulnerability Check:** `dotnet list package --vulnerable --include-transitive` reports zero unmitigated Critical/High CVEs.

## 2. Desktop Client Checks (WinForms / WPF Only)
- [ ] **Trimming Disabled:** `<PublishTrimmed>false</PublishTrimmed>` verified across `.csproj`/`.vbproj` and `.pubxml` profiles (`REL001`).
- [ ] **Bitness & Native DLLs:** `win-x86` vs `win-x64` verified against COM/ActiveX/OLEDB dependencies; native DLLs (`WebView2Loader.dll`, `SNI`, `vcruntime`) present in publish folder.
- [ ] **Authenticode Signing:** `.exe`, `.dll`, installer, and ClickOnce manifests signed with organization SHA-256 certificate + RFC 3161 timestamp server.
- [ ] **MSIX / Per-User Path Safety:** Mutable logs, cache files, and settings write to `%LOCALAPPDATA%`, never `Application.StartupPath`.

## 3. Web, API & Database Migration Safety (Server Workloads Only)
- [ ] **Zero Startup DDL:** Confirmed zero `Database.Migrate()` / `MigrateAsync()` calls in `Program.cs`/`Startup.cs` (`REL002`).
- [ ] **EF Core Migration Bundle / Idempotent SQL:** Self-contained `efbundle` (or `--idempotent` SQL script) generated and tested against a staging snapshot; schema changes follow **Expand-and-Contract** so `N-1` code stays operational.
- [ ] **Production Configuration:** Zero `localhost` / `127.0.0.1` endpoints in `appsettings.Production.json` (`REL004`), zero hardcoded secrets in tracked configs, and `ValidateOnStart()` wired on critical `IOptions<T>`.
- [ ] **IIS / Container Isolation:** Dedicated IIS Application Pool (`No Managed Code`, `InProcess`) OR non-root Linux container (`USER $APP_UID` / `chiseled-extra` if ICU globalization is required).
- [ ] **Split Health Probes:** `/health/live` (process-only) and `/health/ready` (DB/dependency readiness) verified (`REL005`).

## 4. 5-Minute Rollback Runbook
- **Pre-Migration Backup / PITR Verified At (UTC):** `<timestamp>`
- **Abort Trigger Criteria:** `</health/ready != 200 OK within 30s OR HTTP 5xx > 1% for 3m>`
- **Exact Binary Rollback Command:**
  ```powershell
  # Example (IIS immutable folder switch or kubectl rollout undo):
  # kubectl rollout undo deployment/app-api -n prod
  ```
- **Database Compatibility on Rollback:** `<Confirmed Expand-only additive migration — safe to revert binaries to N-1 without DB down-migration>`
