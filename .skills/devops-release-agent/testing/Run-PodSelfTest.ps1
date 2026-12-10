<#
.SYNOPSIS
    Self-test harness for Pod 10 (devops-release-agent).
.DESCRIPTION
    Creates temporary unsafe and production-ready .NET desktop + web fixtures in $env:TEMP:
      - Unsafe fixture: WinForms .csproj with <PublishTrimmed>true</PublishTrimmed> and <DebugType>none</DebugType>,
        plus ASP.NET Core Web .csproj with Program.cs calling db.Database.Migrate(), missing health checks,
        and appsettings.Production.json containing localhost URLs.
      - Ready fixture: Properly configured WinForms .csproj (<PublishTrimmed>false</PublishTrimmed>, portable PDBs)
        and ASP.NET Core Web .csproj with AddHealthChecks/MapHealthChecks, zero Database.Migrate(), and clean prod config.
    Executes Test-ReleaseReadiness.ps1 against both, verifies all release blockers are caught on unsafe fixtures and
    ready fixtures score 100/100, cleans up temp directory, and exits 0.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$podRoot = Split-Path -Parent $PSScriptRoot
$auditorScript = Join-Path $podRoot 'scripts\Test-ReleaseReadiness.ps1'

if (-not (Test-Path -LiteralPath $auditorScript)) {
    throw "Release readiness script not found at: $auditorScript"
}

$tempRoot  = Join-Path ([System.IO.Path]::GetTempPath()) ("devops_release_selftest_" + [Guid]::NewGuid().ToString('N'))
$unsafeDir = Join-Path $tempRoot 'unsafe'
$readyDir  = Join-Path $tempRoot 'ready'

$unsafeDesktopDir = Join-Path $unsafeDir 'DesktopClient'
$unsafeWebDir     = Join-Path $unsafeDir 'BillingApi'
$readyDesktopDir  = Join-Path $readyDir  'DesktopClient'
$readyWebDir      = Join-Path $readyDir  'BillingApi'

New-Item -ItemType Directory -Path $unsafeDesktopDir -Force | Out-Null
New-Item -ItemType Directory -Path $unsafeWebDir -Force | Out-Null
New-Item -ItemType Directory -Path $readyDesktopDir -Force | Out-Null
New-Item -ItemType Directory -Path $readyWebDir -Force | Out-Null

try {
    # 1. Unsafe WinForms .csproj (PublishTrimmed=true + DebugType=none)
    $unsafeDesktopProj = @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net8.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms>
    <PublishTrimmed>true</PublishTrimmed>
    <DebugType>none</DebugType>
  </PropertyGroup>
</Project>
'@
    [System.IO.File]::WriteAllText((Join-Path $unsafeDesktopDir 'DesktopClient.csproj'), $unsafeDesktopProj, [System.Text.Encoding]::UTF8)

    # 2. Unsafe ASP.NET Core Web .csproj + Program.cs with Database.Migrate() + localhost appsettings.Production.json
    $unsafeWebProj = @'
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
  </PropertyGroup>
</Project>
'@
    [System.IO.File]::WriteAllText((Join-Path $unsafeWebDir 'BillingApi.csproj'), $unsafeWebProj, [System.Text.Encoding]::UTF8)

    $unsafeProgramCs = @'
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DbContext>();
    db.Database.Migrate();
}

app.MapGet("/", () => "Hello");
app.Run();
'@
    [System.IO.File]::WriteAllText((Join-Path $unsafeWebDir 'Program.cs'), $unsafeProgramCs, [System.Text.Encoding]::UTF8)

    $unsafeProdJson = @'
{
  "PaymentGateway": {
    "BaseUrl": "http://localhost:5099/api"
  }
}
'@
    [System.IO.File]::WriteAllText((Join-Path $unsafeWebDir 'appsettings.Production.json'), $unsafeProdJson, [System.Text.Encoding]::UTF8)

    # Run auditor on unsafe fixtures
    $unsafeOutput = & $auditorScript -TargetPath $unsafeDir | Out-String
    $unsafeReport = $unsafeOutput | ConvertFrom-Json

    if ($unsafeReport.ReleaseReady -ne $false) {
        throw "Expected ReleaseReady=false on unsafe fixtures, got ReleaseReady=$($unsafeReport.ReleaseReady)"
    }
    if ($unsafeReport.Summary.Critical -lt 2) {
        throw "Expected at least 2 Critical blockers (REL001 PublishTrimmed + REL002 Database.Migrate), got $($unsafeReport.Summary.Critical)"
    }
    if ($unsafeReport.Summary.High -lt 2) {
        throw "Expected at least 2 High blockers (REL003 DebugType=none + REL004 localhost prod config), got $($unsafeReport.Summary.High)"
    }

    $triggeredRules = @($unsafeReport.Findings | ForEach-Object { $_.RuleId } | Select-Object -Unique)
    foreach ($rule in @('REL001', 'REL002', 'REL003', 'REL004', 'REL005')) {
        if ($triggeredRules -notcontains $rule) {
            throw "Expected release rule '$rule' was not triggered! Triggered rules: $($triggeredRules -join ', ')"
        }
    }

    # 3. Clean Production-Ready Fixtures
    $readyDesktopProj = @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net8.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms>
    <PublishTrimmed>false</PublishTrimmed>
    <PublishReadyToRun>true</PublishReadyToRun>
    <DebugType>portable</DebugType>
  </PropertyGroup>
</Project>
'@
    [System.IO.File]::WriteAllText((Join-Path $readyDesktopDir 'DesktopClient.csproj'), $readyDesktopProj, [System.Text.Encoding]::UTF8)

    $readyWebProj = @'
<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <DebugType>portable</DebugType>
  </PropertyGroup>
</Project>
'@
    [System.IO.File]::WriteAllText((Join-Path $readyWebDir 'BillingApi.csproj'), $readyWebProj, [System.Text.Encoding]::UTF8)

    $readyProgramCs = @'
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();

var app = builder.Build();
app.MapHealthChecks("/health/live");
app.MapHealthChecks("/health/ready");
app.Run();
'@
    [System.IO.File]::WriteAllText((Join-Path $readyWebDir 'Program.cs'), $readyProgramCs, [System.Text.Encoding]::UTF8)

    $readyProdJson = @'
{
  "PaymentGateway": {
    "BaseUrl": "https://payments.corp.internal/api"
  }
}
'@
    [System.IO.File]::WriteAllText((Join-Path $readyWebDir 'appsettings.Production.json'), $readyProdJson, [System.Text.Encoding]::UTF8)

    $readyOutput = & $auditorScript -TargetPath $readyDir | Out-String
    $readyReport = $readyOutput | ConvertFrom-Json

    if ($readyReport.ReleaseReady -ne $true -or $readyReport.ReadinessScore -ne 100) {
        throw "Expected ReleaseReady=true and ReadinessScore=100 on clean fixtures, got: $readyOutput"
    }

    Write-Host "[PASS] devops-release-agent self-test passed (UnsafeScore=$($unsafeReport.ReadinessScore), Blockers=$($unsafeReport.BlockerCount); ReadyScore=$($readyReport.ReadinessScore))."
    exit 0
}
finally {
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
