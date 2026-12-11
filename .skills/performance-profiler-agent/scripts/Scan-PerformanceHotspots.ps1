<#
.SYNOPSIS
    Deterministic scanner for common .NET performance & allocation hotspots (C# & VB.NET).
.DESCRIPTION
    Flags:
    - PERF001: new Regex(...) / New Regex(...) allocated inside method bodies instead of static/GeneratedRegex
    - PERF002: String concatenation (+= or &=) inside tight for/foreach/while/For loops
    - PERF003: DataGridViewAutoSizeColumnsMode.AllCells / AutoResizeColumns(AllCells) UI stall hazard
    - PERF004: Legacy non-generic ArrayList / Hashtable boxing collections
    - PERF005: Multiple .ToList() / .Count() re-enumeration smells on single LINQ chain
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$Path = (Get-Location).Path
)

$ErrorActionPreference = "Stop"
$resolved = (Resolve-Path -LiteralPath $Path).Path
$excludePattern = '\\(\.git|\.vs|bin|obj|node_modules|\.skills|packages)\\'

$files = if (Test-Path -LiteralPath $resolved -PathType Leaf) {
    @(Get-Item -LiteralPath $resolved)
} else {
    @(Get-ChildItem -LiteralPath $resolved -Recurse -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Extension -in @('.cs', '.vb') -and $_.Name -notlike '*.Designer.*' -and $_.FullName -notmatch $excludePattern })
}

$findings = @()
function Add-Finding([string]$Id, [string]$Sev, [string]$File, [int]$Line, [string]$Msg) {
    $script:findings += [PSCustomObject]@{ ruleId = $Id; severity = $Sev; file = $File; line = $Line; message = $Msg }
}

foreach ($f in $files) {
    $lines = Get-Content -LiteralPath $f.FullName -ErrorAction SilentlyContinue
    $inLoopDepth = 0
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $l = $lines[$i].Trim()
        if ($l.StartsWith("//") -or $l.StartsWith("'")) { continue }
        $ln = $i + 1

        if ($l -match '(?i)^(for|foreach|while|do\s+while|for\s+each)\b') { $inLoopDepth++ }
        if ($l -match '(?i)^(next\b|end\s+while\b|loop\b|\})' -and $inLoopDepth -gt 0) { $inLoopDepth-- }

        if ($l -match '(?i)\bnew\s+Regex\s*\(' -and $l -notmatch '(?i)\b(static|Shared)\b') {
            Add-Finding "PERF001" "Medium" $f.FullName $ln "Regex instantiated without static/Shared caching or [GeneratedRegex]; allocates and recompiles repeatedly."
        }
        if ($inLoopDepth -gt 0 -and $l -match '(?i)\b\w+\s*(\+=|&=)\s*("|\$"|\w+)') {
            if ($l -match '(&=|"\s*|\$")') {
                Add-Finding "PERF002" "Medium" $f.FullName $ln "Possible string concatenation inside loop; use StringBuilder to avoid O(N^2) allocations."
            }
        }
        if ($l -match '(?i)(AutoSizeColumnsMode\s*=\s*.*AllCells|AutoResizeColumns\s*\(\s*.*AllCells)') {
            Add-Finding "PERF003" "High" $f.FullName $ln "DataGridView AllCells auto-sizing measures every row and freezes large grids; use DisplayedCells or explicit widths."
        }
        if ($l -match '(?i)\bnew\s+(ArrayList|Hashtable)\s*\(') {
            Add-Finding "PERF004" "Medium" $f.FullName $ln "Legacy non-generic ArrayList/Hashtable causes value-type boxing; use List<T> / Dictionary<TKey,TValue>."
        }
        if ($l -match '\.ToList\s*\(\s*\)\s*\.\s*(Where|Select|OrderBy|Count|Any)\s*\(') {
            Add-Finding "PERF005" "Medium" $f.FullName $ln "Premature .ToList() materialization before LINQ filtering/counting; keep query deferred until final projection."
        }
    }
}

$blocking = @($findings | Where-Object { $_.severity -in @("Critical", "High") }).Count
[PSCustomObject]@{
    scannedPath   = $resolved
    filesScanned  = $files.Count
    totalFindings = $findings.Count
    blockingCount = $blocking
    passed        = ($blocking -eq 0)
    findings      = $findings
} | ConvertTo-Json -Depth 5

if ($blocking -gt 0) { exit 1 }
exit 0
