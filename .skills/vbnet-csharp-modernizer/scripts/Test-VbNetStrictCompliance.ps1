<#
.SYNOPSIS
    Deterministic VB.NET Strictness, Modernization & Legacy Risk Scanner (Windows PowerShell 5.1+).
.DESCRIPTION
    Scans .vbproj and .vb files under a target directory (excluding bin, obj, .git, .skills, packages)
    and flags:
    - VB001: .vbproj missing <OptionStrict>On</OptionStrict> or set to Off
    - VB002: .vb file explicitly sets Option Strict Off (outside ComBridge/LateBind wrapper files)
    - VB003: Legacy On Error Resume Next / On Error GoTo error handling
    - VB004: Legacy eager IIf(...) usage instead of short-circuit If(...)
    - VB005: Non-event Async Sub method (unobserved exception crash hazard)
    - VB006: Legacy packages.config or non-SDK .vbproj detected
    - VB007: Application.DoEvents() re-entrancy smell
    - VB008: Potential SQL string concatenation via & operator
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Path = (Get-Location).Path
)

$ErrorActionPreference = "Stop"
$resolved = (Resolve-Path -LiteralPath $Path).Path
$excludePattern = '\\(\.git|\.vs|bin|obj|node_modules|\.skills|packages)\\'

$findings = @()
function Add-Finding([string]$RuleId, [string]$Severity, [string]$File, [int]$Line, [string]$Message) {
    $script:findings += [PSCustomObject]@{
        ruleId   = $RuleId
        severity = $Severity
        file     = $File
        line     = $Line
        message  = $Message
    }
}

$vbProjs = @(Get-ChildItem -LiteralPath $resolved -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -ieq ".vbproj" -and $_.FullName -notmatch $excludePattern })

foreach ($proj in $vbProjs) {
    $raw = Get-Content -LiteralPath $proj.FullName -Raw -ErrorAction SilentlyContinue
    if (-not $raw) { continue }
    if ($raw -notmatch '<OptionStrict>\s*On\s*</OptionStrict>') {
        Add-Finding "VB001" "High" $proj.FullName 1 "Project does not enforce <OptionStrict>On</OptionStrict>."
    }
    if ($raw -notmatch '<Project\s+[^>]*Sdk\s*=') {
        Add-Finding "VB006" "Info" $proj.FullName 1 "Legacy non-SDK .vbproj format detected; consider migrating to SDK-style."
    }
    if (Test-Path -LiteralPath (Join-Path $proj.DirectoryName "packages.config")) {
        Add-Finding "VB006" "Info" (Join-Path $proj.DirectoryName "packages.config") 1 "Legacy packages.config detected; migrate to PackageReference."
    }
}

$vbFiles = @(Get-ChildItem -LiteralPath $resolved -Recurse -File -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -ieq ".vb" -and $_.Name -notlike "*.Designer.vb" -and $_.FullName -notmatch $excludePattern })

foreach ($f in $vbFiles) {
    $lines = Get-Content -LiteralPath $f.FullName -ErrorAction SilentlyContinue
    $isComWrapper = ($f.Name -match '(?i)(ComBridge|LateBind|InteropWrapper)')
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        $trimmed = $line.Trim()
        if ($trimmed.StartsWith("'")) { continue }
        $ln = $i + 1

        if ($trimmed -match '(?i)^Option\s+Strict\s+Off\b' -and -not $isComWrapper) {
            Add-Finding "VB002" "High" $f.FullName $ln "Option Strict Off outside an isolated COM/LateBind wrapper file."
        }
        if ($trimmed -match '(?i)\bOn\s+Error\s+(Resume\s+Next|GoTo)\b') {
            Add-Finding "VB003" "High" $f.FullName $ln "Legacy 'On Error' statement; replace with structured Try/Catch."
        }
        if ($trimmed -match '(?i)\bIIf\s*\(') {
            Add-Finding "VB004" "Medium" $f.FullName $ln "Eager IIf() evaluates both branches; replace with short-circuit If(cond, a, b)."
        }
        if ($trimmed -match '(?i)\bAsync\s+Sub\s+\w+' -and $trimmed -notmatch '(?i)\bHandles\b' -and $trimmed -notmatch '(?i)_[A-Za-z]+\s*\(\s*sender\b') {
            Add-Finding "VB005" "High" $f.FullName $ln "Non-event Async Sub detected; return Task via Async Function to prevent unhandled process crashes."
        }
        if ($trimmed -match '(?i)\bApplication\.DoEvents\s*\(') {
            Add-Finding "VB007" "Medium" $f.FullName $ln "Application.DoEvents() causes UI re-entrancy bugs; replace with Async/Await."
        }
        if ($trimmed -match '(?i)"\s*(SELECT|INSERT|UPDATE|DELETE)\b[^"]*"\s*&') {
            Add-Finding "VB008" "Critical" $f.FullName $ln "Potential SQL injection via string concatenation (&); use parameterized SqlCommand."
        }
    }
}

$highOrCrit = @($findings | Where-Object { $_.severity -in @("Critical", "High") }).Count
$report = [PSCustomObject]@{
    scannedPath     = $resolved
    vbprojCount     = $vbProjs.Count
    vbFileCount     = $vbFiles.Count
    totalFindings   = $findings.Count
    blockingCount   = $highOrCrit
    passed          = ($highOrCrit -eq 0)
    findings        = $findings
}

$report | ConvertTo-Json -Depth 5
if ($highOrCrit -gt 0) { exit 1 }
exit 0
