<#
.SYNOPSIS
    Self-test for vbnet-csharp-modernizer's Test-VbNetStrictCompliance.ps1 scanner.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$scriptPath = Join-Path (Split-Path -Parent $PSScriptRoot) "scripts\Test-VbNetStrictCompliance.ps1"
$tempDir = Join-Path $env:TEMP ("vbnet-pod-selftest-" + [guid]::NewGuid().ToString("N"))
$badDir = Join-Path $tempDir "bad"
$goodDir = Join-Path $tempDir "good"
New-Item -ItemType Directory -Path $badDir, $goodDir -Force | Out-Null

try {
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0-windows</TargetFramework>
    <OptionStrict>Off</OptionStrict>
  </PropertyGroup>
</Project>
"@ | Set-Content -LiteralPath (Join-Path $badDir "LegacyApp.vbproj") -Encoding UTF8

    @"
Option Strict Off
Public Class LegacyService
    Public Async Sub LoadDataAsync()
        On Error Resume Next
        Dim x = IIf(True, 1, 2)
        Application.DoEvents()
        Dim sql = "SELECT * FROM Users WHERE Name = '" & x & "'"
    End Sub
End Class
"@ | Set-Content -LiteralPath (Join-Path $badDir "LegacyService.vb") -Encoding UTF8

    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <OptionStrict>On</OptionStrict>
    <OptionExplicit>On</OptionExplicit>
    <OptionInfer>On</OptionInfer>
  </PropertyGroup>
</Project>
"@ | Set-Content -LiteralPath (Join-Path $goodDir "CleanApp.vbproj") -Encoding UTF8

    @"
Option Strict On
Option Explicit On
Public Class CleanService
    Public Async Function LoadDataAsync() As Task(Of Integer)
        Dim x As Integer = If(True, 1, 2)
        Await Task.Yield()
        Return x
    End Function
End Class
"@ | Set-Content -LiteralPath (Join-Path $goodDir "CleanService.vb") -Encoding UTF8

    $badJson = & powershell -NoProfile -ExecutionPolicy Bypass -File $scriptPath -Path $badDir
    $badCode = $LASTEXITCODE
    $badObj = $badJson | ConvertFrom-Json
    $ruleIds = @($badObj.findings | ForEach-Object { $_.ruleId })
    foreach ($expected in @("VB001", "VB002", "VB003", "VB004", "VB005", "VB007", "VB008")) {
        if ($ruleIds -notcontains $expected) {
            throw "Expected scanner to detect $expected on bad fixture. Detected: $($ruleIds -join ', ')"
        }
    }
    if ($badCode -ne 1) {
        throw "Expected exit code 1 on bad fixture, got $badCode"
    }

    $goodJson = & powershell -NoProfile -ExecutionPolicy Bypass -File $scriptPath -Path $goodDir
    $goodCode = $LASTEXITCODE
    $goodObj = $goodJson | ConvertFrom-Json
    if ($goodCode -ne 0 -or -not $goodObj.passed -or $goodObj.totalFindings -ne 0) {
        throw "Expected clean fixture to pass with 0 findings. Got: $goodJson (exit=$goodCode)"
    }

    Write-Output "[PASS] vbnet-csharp-modernizer self-test passed (BadFindings=$($badObj.totalFindings) exit=1; CleanPassed=True exit=0)."
    exit 0
} finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
