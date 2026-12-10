<#
.SYNOPSIS
    Self-test for qa-testing-agent's Invoke-SmartDotNetTest.ps1 TRX parser.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$scriptPath = Join-Path (Split-Path -Parent $PSScriptRoot) "scripts\Invoke-SmartDotNetTest.ps1"
$tempDir = Join-Path $env:TEMP ("qa-pod-selftest-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tempDir -Force | Out-Null

try {
    $failTrx = Join-Path $tempDir "mixed.trx"
    @"
<?xml version="1.0" encoding="utf-8"?>
<TestRun id="11111111-1111-1111-1111-111111111111" name="SelfTest" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>
    <UnitTestResult testName="InvoiceCalculator_ValidItems_CalculatesTax" outcome="Passed" duration="00:00:00.012" />
    <UnitTestResult testName="FrmOrderPresenter_EmptyCustomer_ShowsError" outcome="Failed" duration="00:00:00.031">
      <Output>
        <ErrorInfo>
          <Message>Assert.Equal() Failure: Expected 'Customer required', Actual ''</Message>
          <StackTrace>at OrderPresenterTests.FrmOrderPresenter_EmptyCustomer_ShowsError() in OrderPresenterTests.vb:line 42</StackTrace>
        </ErrorInfo>
      </Output>
    </UnitTestResult>
  </Results>
  <ResultSummary outcome="Failed">
    <Counters total="2" executed="2" passed="1" failed="1" notExecuted="0" />
  </ResultSummary>
</TestRun>
"@ | Set-Content -LiteralPath $failTrx -Encoding UTF8

    $passTrx = Join-Path $tempDir "pass.trx"
    @"
<?xml version="1.0" encoding="utf-8"?>
<TestRun id="22222222-2222-2222-2222-222222222222" name="SelfTestPass" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>
    <UnitTestResult testName="InvoiceCalculator_ValidItems_CalculatesTax" outcome="Passed" duration="00:00:00.010" />
  </Results>
  <ResultSummary outcome="Completed">
    <Counters total="1" executed="1" passed="1" failed="0" notExecuted="0" />
  </ResultSummary>
</TestRun>
"@ | Set-Content -LiteralPath $passTrx -Encoding UTF8

    $failJson = & powershell -NoProfile -ExecutionPolicy Bypass -File $scriptPath -ParseTrxPath $failTrx
    $failCode = $LASTEXITCODE
    $failObj = $failJson | ConvertFrom-Json
    if ($failCode -ne 1 -or $failObj.passed -ne 1 -or $failObj.failed -ne 1 -or $failObj.failures.Count -ne 1) {
        throw "Expected mixed TRX parse to report passed=1, failed=1, exit=1. Got: $failJson (exit=$failCode)"
    }

    $passJson = & powershell -NoProfile -ExecutionPolicy Bypass -File $scriptPath -ParseTrxPath $passTrx
    $passCode = $LASTEXITCODE
    $passObj = $passJson | ConvertFrom-Json
    if ($passCode -ne 0 -or -not $passObj.allPassed -or $passObj.passed -ne 1) {
        throw "Expected pass TRX parse to report allPassed=true, passed=1, exit=0. Got: $passJson (exit=$passCode)"
    }

    Write-Output "[PASS] qa-testing-agent self-test passed (MixedTRX: passed=1 failed=1 exit=1; PassTRX: passed=1 exit=0)."
    exit 0
} finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
