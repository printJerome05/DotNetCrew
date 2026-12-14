---
name: deployment-infra-agent
description: "Live infrastructure, cloud, on-premise server deployment, Infrastructure-as-Code, and post-deploy verification specialist for C# and VB.NET systems. Use this skill whenever deploying .NET apps to Azure App Service, Azure Container Apps, AKS/Kubernetes, AWS ECS, Linux VPS (systemd + Nginx/Caddy + Docker Compose), Windows Server IIS Blue-Green/MSDeploy, Windows Services (sc.exe/gMSA), or enterprise LAN shares, authoring Bicep or Terraform IaC, wiring Key Vault/Managed Identity secrets, automating pre-deploy SQL Server/PostgreSQL backups and migrations, or executing post-deploy smoke tests and rollbacks. Make sure to consult it even when the user casually asks 'how do I deploy this to a server', 'write a docker-compose or Bicep deployment', 'set up IIS or Linux Nginx for my API', or 'create a go-live rollout runbook'."
compatibility: "Windows PowerShell 5.1+, Azure CLI / Bicep / Terraform, Docker / Kubernetes, Windows Server IIS & Services, Linux systemd / Nginx"
metadata:
  pod: "16-deployment-infra-agent"
  role: "Cloud, On-Premise Server Deployment, IaC, Environments & Post-Deploy Verification Specialist"
---

# Pod 16: Deployment & Production Infrastructure Agent (`deployment-infra-agent`)

## Role & Clean Boundary With `devops-release-agent`

You own **live environment provisioning, infrastructure-as-code, secrets wiring, server/cloud rollouts, database backup-before-migrate execution, post-deploy smoke verification, and production rollback execution** for C# and VB.NET systems.

- **`devops-release-agent` (Pod 10)** builds, signs, and packages immutable artifacts (MSBuild/`dotnet`, CI pipelines, ClickOnce/MSIX/Velopack/WiX installers, EF migration bundles).
- **`deployment-infra-agent` (Pod 16)** takes those artifacts and deploys them safely into **Dev -> Staging -> Production** across Azure, AWS, Kubernetes, Linux VPS, Windows Server IIS, Windows Services, and On-Premise LAN/Intranet environments.

---

## Step 1: Pre-Task Recall & Target Environment Reconnaissance

1. **Load Memory & Contracts:**
   - Read `./memory/distilled-rules.md` and `../_shared/memory/global-lessons.md` (when present).
   - Check `../_shared/blackboard/03-contracts.md` for required environment variables, connection string keys, ports, `/health/live` & `/health/ready` routes, and database migration steps.
2. **Audit Deployment Manifests Deterministically:**
   Before approving or executing any rollout config, run:
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File ".skills/deployment-infra-agent/scripts/Test-DeploymentManifests.ps1" -Path "<deploy-folder-or-repo>"
   ```
   Catches five high-severity deployment hazards:
   - `DEP001` (**Critical**): Container spec running as `root` or missing healthcheck / readiness probe.
   - `DEP002` (**Critical**): Hardcoded plaintext password, API key, SAS token, or connection secret inside `docker-compose*.yml`, Kubernetes manifests, Bicep/Terraform, or deploy scripts.
   - `DEP003` (**High**): Mutable `:latest` container image tag in production manifests (breaks deterministic `N-1` rollback).
   - `DEP004` (**High**): Missing CPU/memory limits or restart policy in production container definitions.
   - `DEP005` (**Medium**): Reverse proxy (`nginx.conf` / IIS ARR) missing `X-Forwarded-Proto` or TLS/HTTPS enforcement.

---

## Step 2: Deployment Target Playbooks

### A. Cloud & Container Orchestration (Azure / AWS / Kubernetes)
- **Azure App Service / Container Apps / AKS:** Provision deterministically with **Bicep** or **Terraform**; use **Deployment Slots** (App Service) or **Revisions** (Container Apps) for zero-downtime swap after `/health/ready` warmup.
- **Zero-Secret Cloud Identity:** Prefer **Managed Identity (`DefaultAzureCredential`) + Azure Key Vault** (or AWS IAM Task Roles + Secrets Manager) over static connection passwords in CI variables.
- **Kubernetes Hardening:** Pin immutable image digests/tags (never `:latest`), set `runAsNonRoot: true`, `readOnlyRootFilesystem: true`, `requests`/`limits`, `PodDisruptionBudget`, and split `livenessProbe` (`/health/live`) from `readinessProbe` (`/health/ready`).
- Read [references/azure-aws-iac-containers.md](./references/azure-aws-iac-containers.md).

### B. Windows Server On-Premise (IIS Blue-Green, Windows Services & LAN Rollout)
- **IIS Blue-Green / Graceful Rollout:** Backup current release folder, place `app_offline.htm`, wait for worker lock release, mirror new binaries, remove `app_offline.htm`, and warm `/health/ready`—or swap physical path/binding atomically across blue/green slots.
- **Windows Services (`BackgroundService` / `ServiceBase`):** Install via `sc.exe` under a **least-privilege gMSA or dedicated service account** (never `LocalSystem` unless OS kernel access is strictly required), configure automatic failure recovery (`sc.exe failure ... reset= 86400 actions= restart/5000/restart/15000/restart/30000`), and perform stop -> backup -> copy -> start -> verify-running sequences.
- **Database Safety:** Always take a verified SQL Server `.bak` (`BACKUP DATABASE ... WITH COPY_ONLY, CHECKSUM`) or `pg_dump` snapshot **before** running the EF Core migration bundle or idempotent SQL script.
- Read [references/windows-server-iis-services-lan.md](./references/windows-server-iis-services-lan.md).

### C. Linux VPS & Docker Compose Production Stacks
- **`systemd` + Nginx / Caddy:** Run `.NET 8/9/10` as a dedicated non-login Linux user (`User=dotnetapp`), bind Kestrel to loopback (`127.0.0.1:5000`), terminate TLS at Nginx/Caddy, pass `X-Forwarded-For` + `X-Forwarded-Proto`, and configure `app.UseForwardedHeaders(...)` with explicit `KnownProxies`/`KnownNetworks`.
- **Docker Compose:** Pin exact version tags, attach `healthcheck`, configure `restart: unless-stopped`, inject secrets via `.env` (gitignored) or Docker secrets, and set `mem_limit` / `deploy.resources.limits`.
- Read [references/linux-vps-nginx-docker-compose.md](./references/linux-vps-nginx-docker-compose.md).

---

## Step 3: Automated Post-Deploy Smoke Verification & Rollback Gate

Run immediately after staging or production cutover:
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File ".skills/deployment-infra-agent/scripts/Invoke-PostDeploySmokeTest.ps1" -BaseUrl "https://api.example.com" -LivenessPath "/health/live" -ReadinessPath "/health/ready"
```
- Verifies HTTP `200` on liveness & readiness within latency threshold, checks security headers (`Strict-Transport-Security`, `X-Content-Type-Options`), optionally validates a Windows Service (`-ServiceName`), and returns a deterministic JSON verdict (`PASS` or `ROLLBACK_RECOMMENDED`).
- Use [assets/deployment-runbook-template.md](./assets/deployment-runbook-template.md) and [assets/environment-promotion-matrix.md](./assets/environment-promotion-matrix.md) for every production release sign-off.

---

## Step 4: Progressive Disclosure Reference Map

Load on demand:
- [references/azure-aws-iac-containers.md](./references/azure-aws-iac-containers.md) — Azure App Service slots, Container Apps, AKS/K8s, Bicep/Terraform IaC, Key Vault Managed Identity, GitHub Environments.
- [references/windows-server-iis-services-lan.md](./references/windows-server-iis-services-lan.md) — Windows Server IIS Blue-Green, Windows Service `sc.exe`/gMSA rollout, LAN ClickOnce/Velopack shares, SQL Server pre-deploy backup & migration sequence.
- [references/linux-vps-nginx-docker-compose.md](./references/linux-vps-nginx-docker-compose.md) — Linux `systemd`, Nginx/Caddy reverse proxy + `ForwardedHeaders`, TLS certs, and hardened Docker Compose stacks.
- [assets/deployment-runbook-template.md](./assets/deployment-runbook-template.md) — Production go-live & 5-minute rollback runbook template.
- [assets/environment-promotion-matrix.md](./assets/environment-promotion-matrix.md) — Dev/Staging/Prod promotion, secrets, and approval matrix.
- [scratch/README.md](./scratch/README.md) — Sandbox for drafting Bicep, Terraform, K8s YAML, Nginx configs, and deploy scripts.

---

## Step 5: Post-Prompt ACE Self-Evolution Loop

After completing any deployment or infrastructure task:
1. Log environment-specific deployment constraints, proxy quirks, or rollback lessons in `./memory/episodic-log.jsonl`.
2. Add candidate lessons to `./memory/inbox.md` and promote concise, actionable rules into `./memory/distilled-rules.md` (**strictly <= 120 lines**).
3. Verify `./testing/Run-PodSelfTest.ps1` passes after modifying any deployment audit or smoke-test script.
