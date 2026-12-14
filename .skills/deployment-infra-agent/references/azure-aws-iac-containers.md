# Cloud Deployment, IaC (Bicep / Terraform) & Kubernetes Playbook for .NET

## 1. Azure App Service (Zero-Downtime Deployment Slots)
- Deploy new binaries to a `staging` slot first, warm `/health/ready` via `WEBSITE_SWAP_WARMUP_PING_PATH=/health/ready`, then execute `az webapp deployment slot swap`.
- Mark connection strings and environment-specific settings as **Deployment Slot Settings** so staging secrets never swap into production.
- Use **System-Assigned Managed Identity** + Azure Key Vault references (`@Microsoft.KeyVault(SecretUri=...)`) instead of storing SQL/Redis passwords in CI secrets.

## 2. Azure Container Apps (ACA) & Kubernetes (AKS / EKS)
- **Immutable Tags:** Always deploy by Git SHA or SemVer digest (`registry.azurecr.io/erp-api:2.1.0@sha256:...`)—never `:latest`.
- **Hardened K8s Pod Security Context:**
  ```yaml
  securityContext:
    runAsNonRoot: true
    runAsUser: 1654
    readOnlyRootFilesystem: true
    allowPrivilegeEscalation: false
  ```
- **Probes & Budgets:** Configure `livenessProbe` on `/health/live`, `readinessProbe` on `/health/ready`, `resources.requests` + `resources.limits`, and a `PodDisruptionBudget` (`minAvailable: 1`) for multi-replica zero-downtime node drains.

## 3. Infrastructure-as-Code (Bicep & Terraform) Discipline
- Never hardcode secrets in `.bicep` or `.tf` files; pass `@secure()` parameters or reference Key Vault / AWS Secrets Manager.
- Gate `main` production deploys behind **GitHub Environments** (`production`) with required human reviewers and OIDC federated login (`azure/login@v2` with `client-id`/`tenant-id`/`subscription-id`—zero long-lived service principal secrets!).
