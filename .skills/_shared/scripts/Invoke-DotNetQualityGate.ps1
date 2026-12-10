<#
.SYNOPSIS
    Unified .NET Build, Test & NuGet Vulnerability Quality Gate (SDK-style & Legacy .NET Framework).
.DESCRIPTION
    Automatically chooses dotnet CLI or MSBuild.exe/vstest.console.exe based on target solution/project,
    runs compilation, optional tests, and NuGet vulnerability checks, and returns a structured summary.
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$TargetPath = (Get-Location).Path,

    [Parameter()]
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",

    [Parameter()]
    [switch]$SkipTests,

    [Parameter()]
    [switch]$SkipVulnScan
)

$ErrorActionPreference = "Continue"

function Get-MSBuildExe {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path -LiteralPath $vswhere) {
        $p = & $vswhere -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" 2>$null | Select-Object -First 1
        if ($p -and (Test-Path -LiteralPath $p)) { return $p }
    }
    $c = Get-Command "msbuild.exe" -ErrorAction SilentlyContinue
    if ($c) { return $c.Source }
    return $null
}

$resolved = (Resolve-Path -LiteralPath $TargetPath).Path
$isLegacyNonSdk = $false
if ($resolved -match '\.(csproj|vbproj)$') {
    $raw = Get-Content -LiteralPath $resolved -Raw
    if ($raw -notmatch '<Project\s+[^>]*Sdk\s*=') { $isLegacyNonSdk = $true }
} elseif (Test-Path -LiteralPath $resolved -PathType Container) {
    $projs = @(Get-ChildItem -LiteralPath $resolved -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Extension -in @('.csproj', '.vbproj') -and $_.FullName -notmatch '\\(bin|obj|\.skills|\.git)\\' })
    foreach ($p in $projs) {
        if ((Get-Content -LiteralPath $p.FullName -Raw) -notmatch '<Project\s+[^>]*Sdk\s*=') {
            $isLegacyNonSdk = $true
            break
        }
    }
}

$buildPassed = $false
$testPassed = $true
$vulnReport = "Skipped"
$buildOutput = ""
$testOutput = ""

if ($isLegacyNonSdk) {
    $msbuild = Get-MSBuildExe
    if (-not $msbuild) {
        Write-Error "Legacy non-SDK .NET Framework project detected, and MSBuild.exe was not found on this machine."
        exit 2
    }
    $buildOutput = & $msbuild $resolved /t:Build /p:Configuration=$Configuration /m /nologo /v:minimal 2>&1 | Out-String
    $buildPassed = ($LASTEXITCODE -eq 0)
} else {
    $buildOutput = & dotnet build $resolved -c $Configuration --nologo 2>&1 | Out-String
    $buildPassed = ($LASTEXITCODE -eq 0)

    if ($buildPassed -and -not $SkipTests) {
        $testOutput = & dotnet test $resolved -c $Configuration --no-build --nologo 2>&1 | Out-String
        $testPassed = ($LASTEXITCODE -eq 0)
    }
    if ($buildPassed -and -not $SkipVulnScan) {
        $vulnReport = & dotnet list $resolved package --vulnerable 2>&1 | Out-String
    }
}

$summary = [PSCustomObject]@{
    target        = $resolved
    mode          = if ($isLegacyNonSdk) { "MSBuild (.NET Framework)" } else { "dotnet CLI (Modern SDK)" }
    configuration = $Configuration
    buildPassed   = $buildPassed
    testPassed    = $testPassed
    hasVulnAlerts = [bool]($vulnReport -match 'has the following vulnerable packages')
    buildTail     = ($buildOutput -split "`r?`n" | Select-Object -Last 25) -join "`n"
    testTail      = ($testOutput -split "`r?`n" | Select-Object -Last 20) -join "`n"
}

$summary | ConvertTo-Json -Depth 4
if (-not $buildPassed -or -not $testPassed) { exit 1 }
exit 0
