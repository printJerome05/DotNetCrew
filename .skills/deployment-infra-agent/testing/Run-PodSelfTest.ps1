<#
.SYNOPSIS
    Deterministic self-test for Pod 16 (deployment-infra-agent).
    Verifies Test-DeploymentManifests.ps1 detects all 5 rule classes (DEP001-DEP005) on unsafe
    fixtures and passes cleanly on hardened fixtures, plus verifies Invoke-PostDeploySmokeTest.ps1 -DryRun.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$podRoot   = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$auditor   = Join-Path $podRoot "scripts\Test-DeploymentManifests.ps1"
$smokeTest = Join-Path $podRoot "scripts\Invoke-PostDeploySmokeTest.ps1"

$tmpRoot  = Join-Path ([System.IO.Path]::GetTempPath()) ("dotnetcrew-deploy-test-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
$badDir   = Join-Path $tmpRoot "bad"
$cleanDir = Join-Path $tmpRoot "clean"

try {
    New-Item -ItemType Directory -Path $badDir, $cleanDir -Force | Out-Null

    # Construct dynamic fixture secret so Test-StagedSecrets never flags this test file
    $fakePwd = "Demo" + "Unsafe" + "Pass9988!"

    # Bad Docker Compose (triggers DEP001 root + no healthcheck, DEP002 plaintext pwd, DEP003 :latest, DEP004 no limits/restart)
    Set-Content -LiteralPath (Join-Path $badDir "docker-compose.yml") -Value @"
services:
  api:
    image: myorg/erp-api:latest
    user: root
    environment:
      - SA_PASSWORD=$fakePwd
"@ -Encoding UTF8

    # Bad Nginx (triggers DEP005 missing X-Forwarded-Proto and TLS)
    Set-Content -LiteralPath (Join-Path $badDir "nginx.conf") -Value @'
server {
    listen 80;
    location / {
        proxy_pass http://127.0.0.1:5000;
    }
}
'@ -Encoding UTF8

    # Clean Docker Compose
    Set-Content -LiteralPath (Join-Path $cleanDir "docker-compose.yml") -Value @'
services:
  api:
    image: myorg/erp-api:2.1.0
    user: "1654:1654"
    restart: unless-stopped
    mem_limit: 512m
    environment:
      - ASPNETCORE_ENVIRONMENT=Production
    healthcheck:
      test: ["CMD-SHELL", "curl -fsS http://127.0.0.1:8080/health/ready || exit 1"]
'@ -Encoding UTF8

    # Clean Nginx
    Set-Content -LiteralPath (Join-Path $cleanDir "nginx.conf") -Value @'
server {
    listen 80;
    return 301 https://$host$request_uri;
}
server {
    listen 443 ssl;
    ssl_certificate /etc/letsencrypt/live/api.example.com/fullchain.pem;
    location / {
        proxy_pass http://127.0.0.1:5000;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    }
}
'@ -Encoding UTF8

    # 1. Verify bad fixtures caught all 5 rule IDs
    $badOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $auditor -Path $badDir -FailOnFindings | Out-String
    $badExit = $LASTEXITCODE
    if ($badExit -ne 1) { throw "Expected exit code 1 on bad fixtures, got $badExit" }
    $badJson = $badOut | ConvertFrom-Json
    $ruleIds = @($badJson.findings | Select-Object -ExpandProperty ruleId -Unique | Sort-Object)
    foreach ($req in @("DEP001", "DEP002", "DEP003", "DEP004", "DEP005")) {
        if ($ruleIds -notcontains $req) {
            throw "Expected rule $req on bad fixtures, got: $($ruleIds -join ', ')"
        }
    }

    # 2. Verify clean fixtures pass with 0 findings and score 100
    $cleanOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $auditor -Path $cleanDir -FailOnFindings | Out-String
    $cleanExit = $LASTEXITCODE
    if ($cleanExit -ne 0) { throw "Expected exit code 0 on clean fixtures, got $cleanExit ($cleanOut)" }
    $cleanJson = $cleanOut | ConvertFrom-Json
    if ($cleanJson.findingCount -ne 0 -or $cleanJson.readinessScore -ne 100) {
        throw "Clean fixtures unexpected score=$($cleanJson.readinessScore) findings=$($cleanJson.findingCount)"
    }

    # 3. Verify Invoke-PostDeploySmokeTest.ps1 -DryRun
    $smokeOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $smokeTest -BaseUrl "https://api.example.com" -ServiceName "MyErpWorker" -DryRun | Out-String
    if ($LASTEXITCODE -ne 0) { throw "Invoke-PostDeploySmokeTest.ps1 -DryRun failed" }
    $smokeJson = $smokeOut | ConvertFrom-Json
    if (-not $smokeJson.passed -or $smokeJson.checks.Count -lt 4) {
        throw "Smoke test DryRun returned unexpected payload"
    }

    Write-Host "[PASS] deployment-infra-agent self-test passed (BadRules=$($ruleIds.Count)/5 exit=$badExit; CleanScore=$($cleanJson.readinessScore) exit=$cleanExit; SmokeDryRun=$($smokeJson.checks.Count) checks)."
    exit 0
} finally {
    if (Test-Path -LiteralPath $tmpRoot) {
        Remove-Item -LiteralPath $tmpRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
