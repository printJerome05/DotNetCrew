<#
.SYNOPSIS
    Deterministic scanner for .NET Reporting, PDF, Excel & Printing anti-patterns (C# & VB.NET).
.DESCRIPTION
    Flags:
    - RPT001: Microsoft.Office.Interop.Excel / CreateObject("Excel.Application") usage (COM zombie risk)
    - RPT002: Crystal Reports ReportDocument instantiated without Close()/Dispose() or Using
    - RPT003: ClosedXML XLWorkbook / ExcelPackage created without using/Using disposal
    - RPT004: PrintDocument with PrintPage handler lacking BeginPrint reset (blank print after PrintPreview)
    - RPT005: AdjustToContents() performance hazard warning on potentially large exports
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
        Where-Object { $_.Extension -in @('.cs', '.vb') -and $_.FullName -notmatch $excludePattern })
}

$findings = @()
function Add-Finding([string]$Id, [string]$Sev, [string]$File, [int]$Line, [string]$Msg) {
    $script:findings += [PSCustomObject]@{ ruleId = $Id; severity = $Sev; file = $File; line = $Line; message = $Msg }
}

foreach ($f in $files) {
    $raw = Get-Content -LiteralPath $f.FullName -Raw -ErrorAction SilentlyContinue
    if (-not $raw) { continue }
    $lines = Get-Content -LiteralPath $f.FullName -ErrorAction SilentlyContinue

    for ($i = 0; $i -lt $lines.Count; $i++) {
        $l = $lines[$i].Trim()
        if ($l.StartsWith("//") -or $l.StartsWith("'")) { continue }
        $ln = $i + 1

        if ($l -match '(?i)(Microsoft\.Office\.Interop\.Excel|CreateObject\s*\(\s*"Excel\.Application")') {
            Add-Finding "RPT001" "High" $f.FullName $ln "Excel COM Interop detected; prefer ClosedXML/EPPlus/MiniExcel to prevent EXCEL.EXE zombie leaks and server hangs."
        }
        if ($l -match '(?i)\bnew\s+ReportDocument\s*\(' -and $l -notmatch '(?i)\busing\b' -and $raw -notmatch '(?i)\.Close\s*\(\s*\)') {
            Add-Finding "RPT002" "Critical" $f.FullName $ln "Crystal Reports ReportDocument without Using/Close(); risks 75 PrintJobLimit crash."
        }
        if ($l -match '(?i)\bnew\s+(XLWorkbook|ExcelPackage)\s*\(' -and $l -notmatch '(?i)\busing\b') {
            Add-Finding "RPT003" "High" $f.FullName $ln "XLWorkbook/ExcelPackage created without using/Using block; dispose deterministically."
        }
        if ($l -match '(?i)\.AdjustToContents\s*\(') {
            Add-Finding "RPT005" "Medium" $f.FullName $ln "AdjustToContents() is O(rows*cols) slow on large exports; set explicit column widths for >10k rows."
        }
    }

    if ($raw -match '(?i)(PrintPageEventArgs|_PrintPage\b|\bPrintPage\b)' -and $raw -notmatch '(?i)(BeginPrint|_BeginPrint\b)') {
        Add-Finding "RPT004" "Medium" $f.FullName 1 "PrintDocument PrintPage handler found without BeginPrint pagination reset (PrintPreview -> Print may print blank)."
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
