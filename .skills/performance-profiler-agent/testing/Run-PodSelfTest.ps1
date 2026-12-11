<#
.SYNOPSIS
    Self-test for performance-profiler-agent's Scan-PerformanceHotspots.ps1 scanner.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$scanner = Join-Path (Split-Path -Parent $PSScriptRoot) "scripts\Scan-PerformanceHotspots.ps1"
$tmp = Join-Path $env:TEMP ("perf-selftest-" + [guid]::NewGuid().ToString("N"))
$bad = Join-Path $tmp "bad"
$good = Join-Path $tmp "good"
New-Item -ItemType Directory -Path $bad, $good -Force | Out-Null

try {
    @"
using System.Collections;
using System.Text.RegularExpressions;
public class SlowCode
{
    public string Run(string[] items, dynamic grid)
    {
        var list = new ArrayList();
        var r = new Regex("^[A-Z]+$");
        string acc = "";
        for (int i = 0; i < items.Length; i++)
        {
            acc += items[i] + ",";
        }
        var c = items.ToList().Where(x => x.Length > 0);
        grid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.AllCells);
        return acc;
    }
}
"@ | Set-Content -LiteralPath (Join-Path $bad "SlowCode.cs") -Encoding UTF8

    @"
using System.Text;
public sealed class FastCode
{
    public string Run(string[] items)
    {
        var sb = new StringBuilder(items.Length * 16);
        for (int i = 0; i < items.Length; i++)
        {
            sb.Append(items[i]).Append(',');
        }
        return sb.ToString();
    }
}
"@ | Set-Content -LiteralPath (Join-Path $good "FastCode.cs") -Encoding UTF8

    $badOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $scanner -Path $bad
    $badCode = $LASTEXITCODE
    $badObj = $badOut | ConvertFrom-Json
    $ids = @($badObj.findings | ForEach-Object { $_.ruleId })
    foreach ($req in @("PERF001", "PERF002", "PERF003", "PERF004", "PERF005")) {
        if ($ids -notcontains $req) { throw "Expected $req on bad fixture; got: $($ids -join ', ')" }
    }
    if ($badCode -ne 1) { throw "Expected exit code 1 on bad fixture, got $badCode" }

    $goodOut = & powershell -NoProfile -ExecutionPolicy Bypass -File $scanner -Path $good
    $goodCode = $LASTEXITCODE
    $goodObj = $goodOut | ConvertFrom-Json
    if ($goodCode -ne 0 -or -not $goodObj.passed -or $goodObj.totalFindings -ne 0) {
        throw "Expected clean fixture to pass with 0 findings. Got: $goodOut"
    }

    Write-Output "[PASS] performance-profiler-agent self-test passed (Bad=5/5 exit=1; Clean=0 exit=0)."
    exit 0
} finally {
    if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
}
