[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$podRoot = Split-Path -Parent $PSScriptRoot
$scannerScript = Join-Path $podRoot "scripts\Scan-DataLayerRisks.ps1"
$tempDir = Join-Path $podRoot ("scratch\_selftest_" + [guid]::NewGuid().ToString("N"))

if (-not (Test-Path -LiteralPath $scannerScript)) {
    throw "Scanner script missing at: $scannerScript"
}

New-Item -ItemType Directory -Path $tempDir -Force | Out-Null

try {
    # 1. Vulnerable C# file: FromSqlRaw($"..."), AddWithValue, Database.Migrate(), and undisposed new SqlConnection
    $badCsPath = Join-Path $tempDir "VulnerableOrderRepo.cs"
    $badCsContent = @'
using System.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

public class VulnerableOrderRepo
{
    public void BootAndQuery(AppDbContext db, string connStr, string status, string code)
    {
        db.Database.Migrate();
        var orders = db.Orders.FromSqlRaw($"SELECT * FROM dbo.Orders WHERE Status = '{status}'");

        var conn = new SqlConnection(connStr);
        conn.Open();
        using var cmd = new SqlCommand("SELECT OrderId FROM dbo.Orders WHERE Code = @Code", conn);
        cmd.Parameters.AddWithValue("@Code", code);
    }
}
'@
    [System.IO.File]::WriteAllText($badCsPath, $badCsContent, [System.Text.UTF8Encoding]::new($false))

    # 2. Vulnerable VB.NET file: "SELECT ... " & input, AddWithValue, and Dim conn As New SqlConnection (no Using)
    $badVbPath = Join-Path $tempDir "VulnerableLedgerDao.vb"
    $badVbContent = @'
Option Strict On
Imports Microsoft.Data.SqlClient

Public Class VulnerableLedgerDao
    Public Sub LoadLedger(connStr As String, acctCode As String)
        Dim conn As New SqlConnection(connStr)
        conn.Open()
        Dim sql As String = "SELECT AccountId, Balance FROM dbo.Accounts WHERE AccountCode = '" & acctCode & "'"
        Using cmd As New SqlCommand(sql, conn)
            cmd.Parameters.AddWithValue("@Code", acctCode)
            cmd.ExecuteNonQuery()
        End Using
    End Sub
End Class
'@
    [System.IO.File]::WriteAllText($badVbPath, $badVbContent, [System.Text.UTF8Encoding]::new($false))

    # 3. Clean C# & VB.NET repositories (should trigger ZERO findings)
    $goodCsPath = Join-Path $tempDir "SafeOrderRepo.cs"
    $goodCsContent = @'
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

public sealed class SafeOrderRepo
{
    public async Task<int> CountByCodeAsync(string connStr, string code, CancellationToken ct)
    {
        await using var conn = new SqlConnection(connStr);
        await conn.OpenAsync(ct);
        await using var cmd = new SqlCommand("SELECT COUNT(1) FROM dbo.Orders WHERE Code = @Code;", conn);
        cmd.Parameters.Add("@Code", SqlDbType.VarChar, 32).Value = code;
        return (int)(await cmd.ExecuteScalarAsync(ct) ?? 0);
    }
}
'@
    [System.IO.File]::WriteAllText($goodCsPath, $goodCsContent, [System.Text.UTF8Encoding]::new($false))

    $goodVbPath = Join-Path $tempDir "SafeLedgerDao.vb"
    $goodVbContent = @'
Option Strict On
Option Explicit On
Imports System.Data
Imports Microsoft.Data.SqlClient

Public NotInheritable Class SafeLedgerDao
    Public Function GetBalance(connStr As String, acctCode As String) As Decimal
        Using conn As New SqlConnection(connStr),
              cmd As New SqlCommand("SELECT Balance FROM dbo.Accounts WHERE AccountCode = @Code;", conn)
            cmd.Parameters.Add("@Code", SqlDbType.VarChar, 25).Value = acctCode
            conn.Open()
            Dim result As Object = cmd.ExecuteScalar()
            If result Is Nothing OrElse Convert.IsDBNull(result) Then Return 0D
            Return Convert.ToDecimal(result)
        End Using
    End Function
End Class
'@
    [System.IO.File]::WriteAllText($goodVbPath, $goodVbContent, [System.Text.UTF8Encoding]::new($false))

    # Verify C# vulnerable detections
    $badCsReport = (& $scannerScript -Path $badCsPath) | ConvertFrom-Json
    if ($badCsReport.countsByRule.SqlConcatenationOrInterpolation -ne 1) {
        throw "Expected C# SqlConcatenationOrInterpolation=1, got $($badCsReport.countsByRule.SqlConcatenationOrInterpolation)"
    }
    if ($badCsReport.countsByRule.AddWithValuePlanCacheRisk -ne 1) {
        throw "Expected C# AddWithValuePlanCacheRisk=1, got $($badCsReport.countsByRule.AddWithValuePlanCacheRisk)"
    }
    if ($badCsReport.countsByRule.StartupDatabaseMigrateRisk -ne 1) {
        throw "Expected C# StartupDatabaseMigrateRisk=1, got $($badCsReport.countsByRule.StartupDatabaseMigrateRisk)"
    }
    if ($badCsReport.countsByRule.UndisposedDbConnectionRisk -ne 1) {
        throw "Expected C# UndisposedDbConnectionRisk=1, got $($badCsReport.countsByRule.UndisposedDbConnectionRisk)"
    }

    # Verify VB.NET vulnerable detections
    $badVbReport = (& $scannerScript -Path $badVbPath) | ConvertFrom-Json
    if ($badVbReport.countsByRule.SqlConcatenationOrInterpolation -ne 1) {
        throw "Expected VB SqlConcatenationOrInterpolation=1, got $($badVbReport.countsByRule.SqlConcatenationOrInterpolation)"
    }
    if ($badVbReport.countsByRule.AddWithValuePlanCacheRisk -ne 1) {
        throw "Expected VB AddWithValuePlanCacheRisk=1, got $($badVbReport.countsByRule.AddWithValuePlanCacheRisk)"
    }
    if ($badVbReport.countsByRule.UndisposedDbConnectionRisk -ne 1) {
        throw "Expected VB UndisposedDbConnectionRisk=1, got $($badVbReport.countsByRule.UndisposedDbConnectionRisk)"
    }

    # Verify clean C# and VB.NET files produce ZERO findings
    $goodCsReport = (& $scannerScript -Path $goodCsPath) | ConvertFrom-Json
    if ($goodCsReport.totalFindings -ne 0) {
        throw "Expected 0 findings on SafeOrderRepo.cs, got $($goodCsReport.totalFindings): $($goodCsReport | ConvertTo-Json -Compress)"
    }

    $goodVbReport = (& $scannerScript -Path $goodVbPath) | ConvertFrom-Json
    if ($goodVbReport.totalFindings -ne 0) {
        throw "Expected 0 findings on SafeLedgerDao.vb, got $($goodVbReport.totalFindings): $($goodVbReport | ConvertTo-Json -Compress)"
    }

    Write-Output "PASS: data-persistence-agent self-test succeeded (C# 4/4 & VB.NET 3/3 risks detected; clean C# and VB.NET repositories reported 0 findings)."
}
finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}

exit 0
