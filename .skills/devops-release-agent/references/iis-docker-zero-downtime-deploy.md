# Zero-Downtime IIS, Docker, EF Core Migration Bundles, Health Probes & Rollback Runbooks

## Table of Contents
1. [IIS Windows Server Hosting Bundle & `AspNetCoreModuleV2`](#1-iis-windows-server-hosting-bundle--aspnetcoremodulev2)
2. [Graceful IIS Deployments with `app_offline.htm` & Warmup](#2-graceful-iis-deployments-with-app_offlinehtm--warmup)
3. [Production Multi-Stage Non-Root Linux `Dockerfile` (Chiseled / `APP_UID`)](#3-production-multi-stage-non-root-linux-dockerfile-chiseled--app_uid)
4. [EF Core Migration Bundles vs `Database.Migrate()` Race Conditions](#4-ef-core-migration-bundles-vs-databasemigrate-race-conditions)
5. [Expand-and-Contract Zero-Downtime Schema Evolution](#5-expand-and-contract-zero-downtime-schema-evolution)
6. [Liveness vs Readiness Health Probes & OpenTelemetry Observability](#6-liveness-vs-readiness-health-probes--opentelemetry-observability)
7. [5-Minute Deterministic Production Rollback Runbook](#7-5-minute-deterministic-production-rollback-runbook)

---

## 1. IIS Windows Server Hosting Bundle & `AspNetCoreModuleV2`

IIS remains a primary production host for enterprise Windows Server `.NET` estates. Most IIS outages stem from four preventable misconfigurations:

1. **`InProcess` vs `OutOfProcess` & The One-App-Per-AppPool Rule:**
   - Default to `hostingModel="inprocess"` inside `web.config` (`<aspNetCore processPath="dotnet" arguments=".\App.Api.dll" stdoutLogEnabled="false" stdoutLogFile=".\logs\stdout" hostingModel="inprocess" />`) for markedly higher throughput and direct IIS lifetime integration.
   - **CRITICAL INVARIANT:** The `.NET` CLR can only load **one** `InProcess` ASP.NET Core host inside a single `w3wp.exe` worker process. Assigning two `InProcess` sites/virtual applications to the same IIS Application Pool immediately crashes the second app with **HTTP Error `500.35` - ANCM Multiple In-Process Applications in same Process**! Always provision a **dedicated IIS Application Pool per ASP.NET Core app**.
2. **Application Pool Hardening:**
   - `.NET CLR Version`: **`No Managed Code`** (IIS only acts as a native reverse proxy/host via `aspnetcorev2.dll`; loading `.NET Framework 4.0` CLR into the pool wastes memory and causes module conflicts).
   - `Start Mode`: **`AlwaysRunning`** + Site `Preload Enabled = True` (eliminates 5-second cold-start latency after scheduled nightly recycles).
   - `Idle Time-out (minutes)`: **`0`** if the app runs `BackgroundService` / `IHostedService` workers or maintains costly caches (otherwise IIS terminates `w3wp.exe` after 20 minutes of quiet HTTP traffic!).
3. **Diagnosing `500.30` (In-Process Start Failure) & `502.5`:**
   - Create the `.\logs` folder with `Modify` ACL for `IIS AppPool\<PoolName>`, temporarily toggle `stdoutLogEnabled="true"` (or inspect Windows Event Viewer -> `Application` -> source `.NET Runtime` / `IIS AspNetCore Module V2`) to capture early DI / `ValidateOnStart()` startup exceptions before `ILogger` initializes, then revert `stdoutLogEnabled="false"` so unrotated stdout logs do not fill `C:`.
4. **Windows Data Protection Key Ring Persistence:**
   - If multiple IIS nodes sit behind an F5/ARR/NGINX load balancer, persist ASP.NET Core DataProtection keys to a shared encrypted location (`PersistKeysToFileSystem` on a secured UNC share + `ProtectKeysWithCertificate`, or Redis/DbContext + Key Vault) so antiforgery tokens and auth cookies survive node failovers and deployments!

---

## 2. Graceful IIS Deployments with `app_offline.htm` & Warmup

Copying `.dll` files directly over a live IIS site triggers file-lock failures (`The process cannot access the file because it is being used by another process (w3wp.exe)`), leaving a half-old, half-new corrupt bin directory!

### Safe PowerShell 5.1 IIS Deployment Sequence
1. Back up the current site directory (or keep immutable release folders `C:\inetpub\releases\20261207-a1b2c3d\` and repoint the IIS physical path!).
2. If deploying in-place: write a clean branded `app_offline.htm` (> 512 bytes so browsers don't replace it with generic error pages) into the site root.
   - `AspNetCoreModuleV2` detects `app_offline.htm`, stops sending new requests, triggers `IHostApplicationLifetime.ApplicationStopping` so in-flight requests and `BackgroundService` `CancellationToken`s drain within `shutdownTimeLimit`, and unloads `w3wp.exe` locks.
3. Wait 2-5 seconds (verifying `.dll` write locks are released), sync new build artifacts via `robocopy` (excluding `app_offline.htm`, `logs\`, and external secrets), then delete `app_offline.htm`.
4. Poll `https://localhost/health/ready` (with proper `Host` header) and abort/rollback immediately if `200 OK` is not returned within 30 seconds.

---

## 3. Production Multi-Stage Non-Root Linux `Dockerfile` (Chiseled / `APP_UID`)

Never build images by copying `bin/Release` from a developer laptop, and never run production containers as `root`:

```dockerfile
# Stage 1: Build & Publish (Layer-cached restore)
FROM mcr.microsoft.com/dotnet/sdk:8.0-noble AS build
WORKDIR /src

# Copy MSBuild governance + project manifests FIRST to maximize Docker layer cache hits
COPY ["Directory.Build.props", "Directory.Packages.props", "./"]
COPY ["src/App.Domain/App.Domain.csproj", "src/App.Domain/"]
COPY ["src/App.Infrastructure/App.Infrastructure.csproj", "src/App.Infrastructure/"]
COPY ["src/App.Api/App.Api.csproj", "src/App.Api/"]
RUN dotnet restore "src/App.Api/App.Api.csproj"

# Copy full source and publish
COPY . .
ARG BUILD_VERSION=1.0.0
ARG GIT_SHA=local
RUN dotnet publish "src/App.Api/App.Api.csproj" \
    --no-restore \
    -c Release \
    -p:Version=${BUILD_VERSION} \
    -p:SourceRevisionId=${GIT_SHA} \
    -p:UseAppHost=false \
    -o /app/publish

# Stage 2: Minimal Non-Root Chiseled Runtime (Zero shell, zero package manager, tiny CVE surface)
FROM mcr.microsoft.com/dotnet/aspnet:8.0-noble-chiseled AS final
WORKDIR /app
EXPOSE 8080

ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_EnableDiagnostics=0

USER $APP_UID
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "App.Api.dll"]
```

- **Globalization Note on `chiseled` / `alpine` Images:** Minimal `chiseled` images omit ICU globalization libraries by default (running in `InvariantGlobalization` mode!). If your app formats localized currencies, parses culture-specific dates, or uses non-ordinal linguistic SQL/string comparisons, either use `8.0-noble-chiseled-extra` (which bundles `icu` + `tzdata`) or install `icu-libs` on Alpine and set `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false`.

---

## 4. EF Core Migration Bundles vs `Database.Migrate()` Race Conditions

### Why `Database.Migrate()` in `Program.cs` Is Prohibited in Production (`REL002`)
1. **Concurrency Hazard:** Rolling updates spin up 2-10 instances concurrently; simultaneous `Database.Migrate()` executions race on schema locks, fail mid-flight, or crash-loop the entire deployment.
2. **Startup Timeout Outages:** Adding an index on a 30M-row table takes 90 seconds—exceeding Kubernetes `startupProbe` or IIS startup timeouts, causing the orchestrator to SIGKILL the process mid-DDL!
3. **Excessive Runtime DB Privileges:** The web application's operational SQL login should hold **only** `db_datareader` + `db_datawriter` (plus specific `EXECUTE` grants)—never `ALTER TABLE` / `DROP TABLE` (`db_ddladmin` / `db_owner`)!

### Safe Pattern: Self-Contained EF Core Migration Bundles
During CI, compile migrations into a standalone executable (`efbundle` / `efbundle.exe`) that requires **no `.NET` SDK or source code** on the deployment runner:

```bash
# 1. Built once during CI alongside the web artifact:
dotnet ef migrations bundle \
  --project src/App.Infrastructure \
  --startup-project src/App.Api \
  --configuration Release \
  --self-contained -r linux-x64 \
  --output ./artifacts/efbundle

# 2. Executed once in CD pipeline (or K8s PreSync Hook / Init Job) using elevated DBA migration credentials:
./artifacts/efbundle --connection "$MIGRATION_ADMIN_CONNECTION_STRING"
```

When DBAs require human review before production execution, generate an idempotent transactional SQL script alongside the bundle:
`dotnet ef migrations script --idempotent --project src/App.Infrastructure --startup-project src/App.Api --output ./artifacts/migrate-idempotent.sql`

---

## 5. Expand-and-Contract Zero-Downtime Schema Evolution

During a rolling blue/green or Kubernetes deployment, **Version `N` (old pods) and Version `N+1` (new pods) query the same database simultaneously**. Furthermore, if Version `N+1` is rolled back 10 minutes after launch, Version `N` must still work against the migrated schema!

Follow the **3-Release Expand-and-Contract Discipline** for destructive changes (renaming/splitting/dropping columns):
1. **Release 1 (Expand):** Add the new nullable column (`PhoneNumberE164 NULL`) via migration bundle; deploy `N+1` code that dual-writes both `Phone` and `PhoneNumberE164` while backfilling existing rows in batches. (Safe instant rollback to `N`!)
2. **Release 2 (Switch Reads):** Switch all reads to `PhoneNumberE164` and stop reading `Phone` (keep writing or default `Phone` if `N` rollback is still possible).
3. **Release 3 (Contract):** Stop referencing `Phone` in EF Core mappings, deploy `N+2` binaries, and *only after `N+2` is stable* run a cleanup migration dropping `Phone`.

---

## 6. Liveness vs Readiness Health Probes & OpenTelemetry Observability

### Split Health Endpoints Correctly in `Program.cs`

```csharp
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: new[] { "live" })
    .AddSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")!,
        name: "sqlserver",
        timeout: TimeSpan.FromSeconds(3),
        tags: new[] { "ready" });

// Startup configuration fail-fast validation
builder.Services.AddOptions<BillingOptions>()
    .BindConfiguration("Billing")
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Map separate probes:
// LIVENESS: Only checks if the Kestrel/.NET process is deadlocked/unresponsive. Zero DB calls!
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
});

// READINESS: Verifies SQL/critical dependencies before load balancer routes user requests.
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});
```

- **OpenTelemetry Baseline:** Wire `OpenTelemetry.Extensions.Hosting` (`AddAspNetCoreInstrumentation`, `AddHttpClientInstrumentation`, `AddRuntimeInstrumentation`) exporting via OTLP (`OTEL_EXPORTER_OTLP_ENDPOINT`) so p95 latency spikes, HTTP 5xx rates, and thread-pool starvation surface within 60 seconds of any release.

---

## 7. 5-Minute Deterministic Production Rollback Runbook

Every production rollout plan must specify how an on-call engineer reverts within 5 minutes without recompiling code:

1. **Trigger Thresholds:** Define objective abort criteria upfront (e.g., `/health/ready` fails > 30s, HTTP 5xx rate > 1% for 3 minutes, or critical checkout/login synthetic test fails).
2. **Binary Rollback (Under 2 Minutes):**
   - **Containers / K8s:** `kubectl rollout undo deployment/app-api` (or redeploy pinned previous image digest `app-api@sha256:...`—never deploy mutable `:latest` tags!).
   - **IIS:** Repoint IIS site physical path back to immutable previous release folder `C:\inetpub\releases\<prev-sha>\` (or restore backed-up release zip via `app_offline.htm` swap).
   - **ClickOnce / Velopack Desktop:** Re-publish signed `N-1` manifest/channel with incremented minimum version if urgent client rollback is required, while keeping backend APIs backward-compatible with both `N-1` and `N` desktop clients!
3. **Database Disposition:**
   - Because all migrations follow **Expand-and-Contract**, **95% of application binary rollbacks require ZERO database down-migration** (additive nullable columns/tables are harmlessly ignored by `N-1` binaries when `SELECT *` without explicit projections is avoided).
   - Only execute a tested down-script or point-in-time DB restore when data corruption occurred—and always verify backup/PITR timestamp **before** running the forward migration bundle.
