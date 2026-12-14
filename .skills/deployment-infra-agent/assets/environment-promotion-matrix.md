# Environment Promotion & Secrets Matrix

| Dimension | Development | Staging / UAT | Production |
| :--- | :--- | :--- | :--- |
| **Trigger** | Local / feature branch | Merge to `main` | Tagged release (`vX.Y.Z`) + manual approval |
| **Artifact Build** | Local `dotnet build` | Immutable CI artifact built once | **Exact same** immutable CI artifact promoted from Staging |
| **Secrets Source** | `dotnet user-secrets` | Staging Key Vault / GitHub Environment | Production Key Vault / Managed Identity / DPAPI (isolated credentials) |
| **Database Migration** | Local dev DB | Automated EF migration bundle after backup | Gated EF migration bundle after verified `.bak`/`pg_dump` backup |
| **Post-Deploy Gate** | Unit tests | Automated `Invoke-PostDeploySmokeTest.ps1` + E2E | Automated `Invoke-PostDeploySmokeTest.ps1` + 15m telemetry watch |
