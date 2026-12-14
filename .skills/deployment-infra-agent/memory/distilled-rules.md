# Distilled Rules — `deployment-infra-agent`

Curated live deployment, infrastructure, and rollout safety rules. Hard budget: **<= 120 lines**.

- **Immutable Artifacts Only:** Never deploy `:latest` container tags or rebuild source code on production servers; promote the exact signed artifact or pinned SHA/SemVer image validated in Staging.
- **Backup Before Schema Migration:** Always take a verified database backup (`WITH COPY_ONLY, CHECKSUM` or `pg_dump`) before running EF Core migration bundles or SQL scripts, and enforce Expand-and-Contract compatibility with `N-1`.
- **Zero Plaintext Secrets in Manifests:** Never commit passwords, API keys, or connection secrets into Docker Compose, Kubernetes YAML, Bicep, Terraform, or deploy scripts; bind via Managed Identity + Key Vault, `secretKeyRef`, or restricted runtime env files (`chmod 600`).
- **Least-Privilege Runtime Identity:** Run Linux containers/services as non-root (`runAsNonRoot: true`, dedicated `systemd` user) and Windows Services under a gMSA or dedicated service account rather than `LocalSystem`.
- **Reverse-Proxy Header Hygiene:** When terminating TLS in Nginx, Caddy, or IIS ARR, forward `X-Forwarded-Proto` and `X-Forwarded-For` and configure `UseForwardedHeaders()` with explicit `KnownProxies`.
- **Mandatory Post-Deploy Smoke Gate:** Run `Invoke-PostDeploySmokeTest.ps1` immediately after every staging or production cutover and initiate the 5-minute `N-1` rollback immediately on `ROLLBACK_RECOMMENDED`.
