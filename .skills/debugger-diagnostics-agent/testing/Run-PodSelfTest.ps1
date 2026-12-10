<#
.SYNOPSIS
    Self-test harness for Pod 07 (debugger-diagnostics-agent).
.DESCRIPTION
    Creates an isolated temporary fixture containing a legacy VB.NET .vbproj with COM + AnyCPU mismatch,
    an App.config with a bindingRedirect trap, a VB.NET WinForms source file with .Result deadlock & Controls.Clear(),
    and a sample IIS / GDI+ crash log. Runs Collect-DotNetDiagSnapshot.ps1 against the fixture, asserts all
    expected JSON detections, cleans up temporary files unconditionally, and exits 0.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"

$podRoot = Split-Path -Parent $PSScriptRoot
$collectorScript = Join-Path $podRoot "scripts\Collect-DotNetDiagSnapshot.ps1"

if (-not (Test-Path -LiteralPath $collectorScript)) {
    Write-Error "Missing collector script: $collectorScript"
    exit 1
}

$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("pod07-selftest-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null

try {
    # 1. Legacy .vbproj fixture with COMReference + AnyCPU + OptionStrict Off
    $vbprojContent = @'
<?xml version="1.0" encoding="utf-8"?>
<Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
  <PropertyGroup>
    <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>
    <PlatformTarget>AnyCPU</PlatformTarget>
    <Prefer32Bit>false</Prefer32Bit>
    <OptionStrict>Off</OptionStrict>
  </PropertyGroup>
  <ItemGroup>
    <COMReference Include="QBFC15Lib">
      <Guid>{00000000-0000-0000-0000-000000000001}</Guid>
    </COMReference>
  </ItemGroup>
</Project>
'@
    [System.IO.File]::WriteAllText((Join-Path $tempRoot "LegacyPos.vbproj"), $vbprojContent)

    # 2. App.config fixture with bindingRedirect + IIS aspNetCore section
    $appConfigContent = @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <runtime>
    <assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1">
      <dependentAssembly>
        <assemblyIdentity name="System.Runtime.CompilerServices.Unsafe" publicKeyToken="b03f5f7f11d50a3a" culture="neutral" />
        <bindingRedirect oldVersion="4.0.4.1" newVersion="6.0.0.0" />
      </dependentAssembly>
    </assemblyBinding>
  </runtime>
  <system.webServer>
    <aspNetCore processPath="dotnet" arguments=".\PosApi.dll" stdoutLogEnabled="false" hostingModel="inprocess" />
  </system.webServer>
</configuration>
'@
    [System.IO.File]::WriteAllText((Join-Path $tempRoot "App.config"), $appConfigContent)

    # 3. Sample VB.NET WinForms source with .Result deadlock, Controls.Clear(), New Font without Using, and IIf
    $vbSourceContent = @'
Public Class FrmRegister
    Private Sub btnCheckout_Click(sender As Object, e As EventArgs) Handles btnCheckout.Click
        Dim receiptId As Integer = _paymentGateway.CaptureAsync().Result
        pnlItems.Controls.Clear()
        Dim headerFont As New Font("Segoe UI", 12.0F)
        Dim labelText As String = CStr(IIf(receiptId > 0, "Paid", "Failed"))
    End Sub

    Private Async Sub SyncInventoryBackground()
        Await Task.Delay(100)
    End Sub
End Class
'@
    [System.IO.File]::WriteAllText((Join-Path $tempRoot "FrmRegister.vb"), $vbSourceContent)

    # 4. Sample production crash log
    $crashLogContent = @'
2026-12-07 02:14:09Z [FTL] HTTP Error 500.30 - ASP.NET Core app failed to start
System.BadImageFormatException: Could not load file or assembly 'Interop.QBFC15Lib' or one of its dependencies.
System.Runtime.InteropServices.ExternalException (0x80004005): A generic error occurred in GDI+.
System.InvalidCastException: Conversion from type 'DBNull' to type 'Decimal' is not valid.
'@
    [System.IO.File]::WriteAllText((Join-Path $tempRoot "production-crash.log"), $crashLogContent)

    $snapshotFile = Join-Path $tempRoot "out\snapshot.json"
    $rawJson = & powershell -NoProfile -ExecutionPolicy Bypass -File $collectorScript -Path $tempRoot -OutputJsonPath $snapshotFile

    if (-not (Test-Path -LiteralPath $snapshotFile)) {
        throw "Snapshot JSON file was not written to $snapshotFile"
    }

    $parsed = $rawJson | ConvertFrom-Json

    # Assertions
    if ($parsed.summary.projects_scanned -ne 1) {
        throw "Expected 1 scanned project, got $($parsed.summary.projects_scanned)"
    }
    if ($parsed.projects[0].architecture_binding_hazards.Count -lt 2) {
        throw "Expected COM+AnyCPU and OptionStrict Off warnings on LegacyPos.vbproj"
    }
    if ($parsed.configs[0].binding_redirects_count -ne 1) {
        throw "Expected 1 bindingRedirect in App.config, got $($parsed.configs[0].binding_redirects_count)"
    }
    if (-not $parsed.configs[0].binding_redirects[0].trap_note) {
        throw "Expected single-version oldVersion trap note on bindingRedirect"
    }
    if ($parsed.summary.deadlock_async_hits -lt 2) {
        throw "Expected at least 2 deadlock/async findings (.Result and unguarded Async Sub), got $($parsed.summary.deadlock_async_hits)"
    }
    if ($parsed.summary.memory_gdi_hits -lt 2) {
        throw "Expected at least 2 memory/GDI findings (Controls.Clear and New Font), got $($parsed.summary.memory_gdi_hits)"
    }
    if ($parsed.summary.vb_runtime_hits -lt 1) {
        throw "Expected VB IIf runtime hazard detection, got $($parsed.summary.vb_runtime_hits)"
    }
    if ($parsed.summary.crash_log_exception_hits -lt 4) {
        throw "Expected 4 crash log exception signatures, got $($parsed.summary.crash_log_exception_hits)"
    }

    Write-Host "[PASS] debugger-diagnostics-agent self-test passed: JSON schema, deadlock, GDI+, bindingRedirect, and crash log detections verified."
    exit 0
}
finally {
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
