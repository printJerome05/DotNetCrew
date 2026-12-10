# Proven Build, Packaging & Deployment Patterns (`devops-release-agent`)

## 1. Graceful PowerShell 5.1 IIS `app_offline.htm` Deployment Script

```powershell
param(
    [Parameter(Mandatory = $true)][string]$ArtifactDir,
    [Parameter(Mandatory = $true)][string]$SitePhysicalPath,
    [Parameter(Mandatory = $true)][string]$HealthReadyUrl
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$appOfflinePath = Join-Path $SitePhysicalPath 'app_offline.htm'
# Must exceed 512 bytes so browsers display the maintenance message cleanly
$offlineHtml = "<!DOCTYPE html><html><head><title>Updating</title></head><body><h1>Applying scheduled update...</h1><!-- " + ('-' * 520) + " --></body></html>"

[System.IO.File]::WriteAllText($appOfflinePath, $offlineHtml, [System.Text.Encoding]::UTF8)
Start-Sleep -Seconds 3

try {
    & robocopy $ArtifactDir $SitePhysicalPath /MIR /XF app_offline.htm appsettings.Production.json /XD logs App_Data /R:3 /W:2 | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "Robocopy failed with exit code $LASTEXITCODE"
    }
}
finally {
    if (Test-Path -LiteralPath $appOfflinePath) {
        Remove-Item -LiteralPath $appOfflinePath -Force
    }
}

$resp = Invoke-WebRequest -Uri $HealthReadyUrl -UseBasicParsing -TimeoutSec 30
if ($resp.StatusCode -ne 200) {
    throw "Health readiness probe returned HTTP $($resp.StatusCode)"
}
```

## 2. Self-Contained EF Core Migration Bundle CI + CD Pattern

```bash
# Build Stage (CI — runs once per commit SHA):
dotnet ef migrations bundle \
  --project src/App.Infrastructure/App.Infrastructure.csproj \
  --startup-project src/App.Api/App.Api.csproj \
  --configuration Release \
  --self-contained \
  --runtime linux-x64 \
  --output ./artifacts/efbundle

# Deploy Stage (CD — runs as single gated pre-deploy job using DBA DDL credentials):
chmod +x ./artifacts/efbundle
./artifacts/efbundle --connection "$DB_MIGRATION_CONNECTION_STRING"
```

## 3. Safe Single-File Self-Contained WPF/WinForms Publish Command (`PublishTrimmed=false`)

```powershell
dotnet publish src/DesktopClient/DesktopClient.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:PublishReadyToRun=true `
  -p:PublishTrimmed=false `
  -p:DebugType=embedded `
  -p:Version=2.4.0 `
  -p:SourceRevisionId=$gitSha `
  -o ./artifacts/desktop-win-x64
```
