<#
.SYNOPSIS
    Compiler-backed Roslyn + Threading + SonarAnalyzer Gate returning a compact, token-saving JSON summary.
.DESCRIPTION
    Runs `dotnet build` with latest-recommended Roslyn analyzers enabled (and optional `dotnet format --verify-no-changes`),
    parses compiler/analyzer errors and warnings (CS*, BC*, CA*, VSTHRD*, S*), groups them by rule ID, and caps output
    to top 20 locations so huge raw MSBuild logs never bloat agent context.
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$TargetPath = (Get-Location).Path,

    [Parameter()]
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",

    [Parameter()]
    [switch]$WarningsAsErrors,

    [Parameter()]
    [switch]$FormatCheck
)

$ErrorActionPreference = "Continue"
$resolved = (Resolve-Path -LiteralPath $TargetPath).Path

$buildArgs = @(
    "build", $resolved,
    "-c", $Configuration,
    "--nologo",
    "-v:minimal",
    "/p:EnableNETAnalyzers=true",
    "/p:AnalysisLevel=latest-recommended",
    "/p:EnforceCodeStyleInBuild=true"
)
if ($WarningsAsErrors) {
    $buildArgs += "/p:TreatWarningsAsErrors=true"
}

$rawBuild = & dotnet @buildArgs 2>&1 | Out-String
$buildExit = $LASTEXITCODE

$diagRegex = '^(?<file>[^(\r\n]+)\((?<line>\d+),(?<col>\d+)\):\s+(?<level>error|warning)\s+(?<code>[A-Z]+\d+):\s+(?<msg>[^\r\n]+)'
$errors = @()
$warnings = @()
$byCode = @{}

foreach ($line in ($rawBuild -split "`r?`n")) {
    if ($line -match $diagRegex) {
        $entry = [PSCustomObject]@{
            code  = $Matches['code']
            level = $Matches['level']
            file  = $Matches['file'].Trim()
            line  = [int]$Matches['line']
            msg   = $Matches['msg'].Trim()
        }
        if (-not $byCode.ContainsKey($entry.code)) { $byCode[$entry.code] = 0 }
        $byCode[$entry.code]++
        if ($entry.level -eq "error") { $errors += $entry } else { $warnings += $entry }
    }
}

$formatPassed = $true
$formatNote = "Skipped"
if ($FormatCheck) {
    $fmtOut = & dotnet format $resolved --verify-no-changes --no-restore 2>&1 | Out-String
    $formatPassed = ($LASTEXITCODE -eq 0)
    $formatNote = if ($formatPassed) { "Clean" } else { ($fmtOut.Trim() -split "`r?`n" | Select-Object -Last 8) -join " | " }
}

$summary = [PSCustomObject]@{
    target         = $resolved
    configuration  = $Configuration
    buildPassed    = ($buildExit -eq 0)
    formatPassed   = $formatPassed
    formatNote     = $formatNote
    errorCount     = $errors.Count
    warningCount   = $warnings.Count
    countsByRule   = $byCode
    topErrors      = @($errors | Select-Object -First 15)
    topWarnings    = @($warnings | Select-Object -First 15)
}

$summary | ConvertTo-Json -Depth 5
if ($buildExit -ne 0 -or -not $formatPassed) { exit 1 }
exit 0
