# Production Deployment Runbook — [System Name] v[X.Y.Z]

## 1. Release Metadata
- **Artifact / Image Tag:** `[e.g., ghcr.io/org/erp-api:2.1.0 or releases/2.1.0]`
- **Target Environment:** `[Staging / Production]`
- **Previous Known-Good Version (N-1):** `[e.g., 2.0.4]`
- **Maintenance Window / Change Ticket:** `[Link / Date]`

## 2. Pre-Deploy Gates
- [ ] CI build, tests, and `security-auditor-agent` audit passed on release commit.
- [ ] `Test-DeploymentManifests.ps1` returned `READY` (`0` Critical/High findings).
- [ ] Database backup verified (`BACKUP DATABASE ... WITH COPY_ONLY, CHECKSUM` or `pg_dump`).
- [ ] Schema changes confirmed **Expand-and-Contract** backward-compatible with `N-1`.

## 3. Ordered Rollout Sequence
1. **Backup Database:** `[Exact backup command & verify checksum]`
2. **Apply Database Migrations:** `[Exact EF Core migration bundle or idempotent SQL script command]`
3. **Deploy Application Artifact:** `[Exact slot swap / IIS swap / sc.exe / systemctl / docker compose / helm command]`
4. **Execute Post-Deploy Smoke Test:**
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File ".skills/deployment-infra-agent/scripts/Invoke-PostDeploySmokeTest.ps1" -BaseUrl "https://<prod-host>"
   ```
5. **Monitor Telemetry (15 Minutes):** Verify HTTP 5xx rate, p95 latency, DB connections, and Event/OTLP error logs.

## 4. 5-Minute Deterministic Rollback Plan
1. **Trigger Criteria:** Smoke test returns `ROLLBACK_RECOMMENDED`, HTTP 5xx > 1%, or critical user workflow fails.
2. **Restore `N-1` Artifact:** `[Exact single command to swap slot / repoint IIS path / redeploy N-1 tag]`
3. **Re-run Smoke Test:** Confirm `N-1` returns `PASS` on `/health/ready`.
4. **Incident Follow-Up:** Capture logs/dumps and hand off to `debugger-diagnostics-agent`.
