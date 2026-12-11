<#
.SYNOPSIS
    Self-test for reporting-printing-agent's Test-ReportingAntiPatterns.ps1 scanner.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$scanner = Join-Path (Split-Path -Parent $PSScriptRoot) "scripts\Test-ReportingAntiPatterns.ps1"
$tmp = Join-Path $env:TEMP ("rpt-selftest-" + [guid]::NewGuid().ToString("N"))
$bad = Join-Path $tmp "bad"
$good = Join-Path $tmp "good"
New-Item -ItemType Directory -Path $bad, $good -Force | Out-Null

try {
    @"
Imports Microsoft.Office.Interop.Excel
Public Class BadExporter
    Public Sub Export()
        Dim rpt = New ReportDocument()
        Dim wb = New XLWorkbook()
        wb.Worksheet(1).Columns().AdjustToContents()
    End Sub
    Private Sub pd_PrintPage(sender As Object, e As Printing.PrintPageEventArgs)
    End Sub
End Class
"@ | Set-Content -LiteralPath (Join-Path $bad "BadExporter.vb") -Encoding UTF8

    @"
using ClosedXML.Excel;
public sealed class CleanExporter
{
    public byte[] Export()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Report");
        ws.Column(1).Width = 24;
        using var ms = new System.IO.MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
"@ | Set-Content -LiteralPath (Join-Path $good "CleanExporter.cs") -Encoding UTF8

    $badOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $scanner -Path $bad
    $badCode = $LASTEXITCODE
    $badObj = $badOut | ConvertFrom-Json
    $ids = @($badObj.findings | ForEach-Object { $_.ruleId })
    foreach ($req in @("RPT001", "RPT002", "RPT003", "RPT004", "RPT005")) {
        if ($ids -notcontains $req) { throw "Expected $req on bad fixture; got: $($ids -join ', ')" }
    }
    if ($badCode -ne 1) { throw "Expected exit code 1 on bad fixture, got $badCode" }

    $goodOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $scanner -Path $good
    $goodCode = $LASTEXITCODE
    $goodObj = $goodOut | ConvertFrom-Json
    if ($goodCode -ne 0 -or -not $goodObj.passed -or $goodObj.totalFindings -ne 0) {
        throw "Expected clean fixture to pass with 0 findings. Got: $goodOut"
    }

    Write-Output "[PASS] reporting-printing-agent self-test passed (Bad=5/5 exit=1; Clean=0 exit=0)."
    exit 0
} finally {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
}
