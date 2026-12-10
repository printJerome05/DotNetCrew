<#
.SYNOPSIS
    Smart .NET Test Runner & TRX Result Parser (Modern dotnet CLI + Legacy .NET Framework vstest.console.exe).
.DESCRIPTION
    Executes tests via `dotnet test --logger trx` (for SDK-style projects) or `vstest.console.exe`
    (for legacy .NET Framework test assemblies), OR parses an existing .trx file via `-ParseTrxPath`,
    returning a structured JSON summary of passed/failed/skipped counts and failure stack traces.
#>
[CmdletBinding()]
param(
    [Parameter(Position = 0)]
    [string]$TargetPath = "",

    [Parameter()]
    [string]$ParseTrxPath = "",

    [Parameter()]
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",

    [Parameter()]
    [string]$Filter = ""
)

$ErrorActionPreference = "Stop"

function Find-VsTestConsole {
    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path -LiteralPath $vswhere) {
        try {
            $found = & $vswhere -latest -find "Common7\IDE\Extensions\TestPlatform\vstest.console.exe" 2>$null | Select-Object -First 1
            if ($found -and (Test-Path -LiteralPath $found)) { return $found }
        } catch {}
    }
    $cmd = Get-Command "vstest.console.exe" -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

function Parse-TrxFile([string]$TrxFile) {
    if (-not (Test-Path -LiteralPath $TrxFile)) {
        throw "TRX file not found: $TrxFile"
    }
    [xml]$xml = Get-Content -LiteralPath $TrxFile -Raw
    $nsMgr = New-Object System.Xml.XmlNamespaceManager($xml.NameTable)
    $nsUri = $xml.DocumentElement.NamespaceURI
    if ($nsUri) {
        $nsMgr.AddNamespace("t", $nsUri)
        $counters = $xml.SelectSingleNode("//t:ResultSummary/t:Counters", $nsMgr)
        $results = $xml.SelectNodes("//t:Results/t:UnitTestResult", $nsMgr)
    } else {
        $counters = $xml.SelectSingleNode("//ResultSummary/Counters")
        $results = $xml.SelectNodes("//Results/UnitTestResult")
    }

    $failures = @()
    foreach ($r in $results) {
        if ($r.outcome -eq "Failed") {
            $msgNode = if ($nsUri) { $r.SelectSingleNode(".//t:ErrorInfo/t:Message", $nsMgr) } else { $r.SelectSingleNode(".//ErrorInfo/Message") }
            $stkNode = if ($nsUri) { $r.SelectSingleNode(".//t:ErrorInfo/t:StackTrace", $nsMgr) } else { $r.SelectSingleNode(".//ErrorInfo/StackTrace") }
            $failures += [PSCustomObject]@{
                testName   = $r.testName
                duration   = $r.duration
                message    = if ($msgNode) { $msgNode.InnerText.Trim() } else { "" }
                stackTrace = if ($stkNode) { $stkNode.InnerText.Trim() } else { "" }
            }
        }
    }

    $total = if ($counters) { [int]$counters.total } else { $results.Count }
    $passed = if ($counters) { [int]$counters.passed } else { (@($results | Where-Object { $_.outcome -eq "Passed" })).Count }
    $failed = if ($counters) { [int]$counters.failed } else { $failures.Count }
    $notExecuted = if ($counters -and $counters.notExecuted) { [int]$counters.notExecuted } else { 0 }

    return [PSCustomObject]@{
        trxPath     = $TrxFile
        total       = $total
        passed      = $passed
        failed      = $failed
        skipped     = $notExecuted
        allPassed   = ($failed -eq 0 -and $total -gt 0)
        failures    = $failures
    }
}

if ($ParseTrxPath) {
    $parsed = Parse-TrxFile -TrxFile $ParseTrxPath
    $parsed | ConvertTo-Json -Depth 6
    if (-not $parsed.allPassed) { exit 1 }
    exit 0
}

if (-not $TargetPath) {
    $TargetPath = (Get-Location).Path
}
$resolved = (Resolve-Path -LiteralPath $TargetPath).Path
$resultsDir = Join-Path $env:TEMP ("dotnet-qa-trx-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $resultsDir -Force | Out-Null

try {
    $trxPath = Join-Path $resultsDir "results.trx"
    $runner = "dotnet test"
    $exitCode = 0

    if ($resolved -match '\.dll$') {
        $vstest = Find-VsTestConsole
        if (-not $vstest) { throw "vstest.console.exe not found for legacy test assembly: $resolved" }
        $runner = "vstest.console.exe"
        $vsArgs = @($resolved, "/Logger:trx;LogFileName=results.trx", "/ResultsDirectory:$resultsDir")
        if ($Filter) { $vsArgs += "/TestCaseFilter:$Filter" }
        & $vstest @vsArgs 2>&1 | Out-Null
        $exitCode = $LASTEXITCODE
    } else {
        $dnArgs = @("test", $resolved, "-c", $Configuration, "--nologo", "--results-directory", $resultsDir, "--logger", "trx;LogFileName=results.trx")
        if ($Filter) { $dnArgs += @("--filter", $Filter) }
        & dotnet @dnArgs 2>&1 | Out-Null
        $exitCode = $LASTEXITCODE
    }

    $foundTrx = @(Get-ChildItem -LiteralPath $resultsDir -Recurse -File | Where-Object { $_.Extension -ieq ".trx" } | Select-Object -First 1)
    if ($foundTrx.Count -gt 0) {
        $parsed = Parse-TrxFile -TrxFile $foundTrx[0].FullName
        $out = [PSCustomObject]@{
            runner    = $runner
            target    = $resolved
            exitCode  = $exitCode
            total     = $parsed.total
            passed    = $parsed.passed
            failed    = $parsed.failed
            skipped   = $parsed.skipped
            allPassed = ($exitCode -eq 0 -and $parsed.failed -eq 0)
            failures  = $parsed.failures
        }
        $out | ConvertTo-Json -Depth 6
        if (-not $out.allPassed) { exit 1 }
        exit 0
    } else {
        $fallback = [PSCustomObject]@{
            runner    = $runner
            target    = $resolved
            exitCode  = $exitCode
            allPassed = ($exitCode -eq 0)
            note      = "No .trx file produced (possible build failure or zero test projects found)."
        }
        $fallback | ConvertTo-Json -Depth 4
        exit $exitCode
    }
} finally {
    if (Test-Path -LiteralPath $resultsDir) {
        Remove-Item -LiteralPath $resultsDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
