# Proven Patterns — `deployment-infra-agent`

## Pre-Deploy Manifest Gate + Post-Deploy Smoke Verification
```powershell
# 1. Audit deployment manifests before rollout
powershell -NoProfile -ExecutionPolicy Bypass -File ".skills/deployment-infra-agent/scripts/Test-DeploymentManifests.ps1" -Path "./deploy" -FailOnFindings

# 2. Verify live cutover immediately after deployment
powershell -NoProfile -ExecutionPolicy Bypass -File ".skills/deployment-infra-agent/scripts/Invoke-PostDeploySmokeTest.ps1" -BaseUrl "https://api.example.com" -LivenessPath "/health/live" -ReadinessPath "/health/ready"
```
