# Proven Secure .NET Remediation Patterns (`security-auditor-agent`)

Use these verified snippets inside audit remediation proposals so implementation pods can drop them straight into C# or VB.NET projects.

## 1. Canonical Path Traversal Guard (`Path.GetFullPath` + Trailing Separator)

```csharp
public static string ResolveSafeChildPath(string rootDirectory, string untrustedFileName)
{
    string normalizedRoot = Path.GetFullPath(rootDirectory);
    if (!normalizedRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
    {
        normalizedRoot += Path.DirectorySeparatorChar;
    }

    string leafName = Path.GetFileName(untrustedFileName);
    if (string.IsNullOrWhiteSpace(leafName))
    {
        throw new ArgumentException("File name is required.", nameof(untrustedFileName));
    }

    string fullCandidate = Path.GetFullPath(Path.Combine(normalizedRoot, leafName));
    if (!fullCandidate.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
    {
        throw new System.Security.SecurityException("Blocked path traversal outside configured root.");
    }

    return fullCandidate;
}
```

## 2. Multi-Tenant Scoped Dapper Read Query (Explicit Claim Binding)

```csharp
public async Task<InvoiceSummaryDto?> GetInvoiceByIdAsync(
    IDbConnection connection,
    Guid tenantIdFromClaims,
    int invoiceId,
    CancellationToken ct)
{
    const string sql = """
        SELECT InvoiceId, InvoiceNumber, TotalAmount, Status
        FROM dbo.Invoices
        WHERE TenantId = @TenantId AND InvoiceId = @InvoiceId;
        """;

    var cmd = new CommandDefinition(
        sql,
        new { TenantId = tenantIdFromClaims, InvoiceId = invoiceId },
        cancellationToken: ct);

    return await connection.QuerySingleOrDefaultAsync<InvoiceSummaryDto>(cmd);
}
```

## 3. VB.NET (`Option Strict On`) Parameterized ADO.NET + Safe `Order By` Allowlist

```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports System.Data
Imports System.Data.SqlClient

Public NotInheritable Class SafeCustomerSearch
    Public Shared Function MapSortColumn(sortKey As String) As String
        Select Case If(sortKey, String.Empty).Trim().ToUpperInvariant()
            Case "NAME" : Return "LastName ASC"
            Case "CREATED" : Return "CreatedUtc DESC"
            Case Else : Return "CustomerId ASC"
        End Select
    End Function

    Public Shared Function BuildSearchCommand(conn As SqlConnection, tenantId As Guid, search As String, sortKey As String) As SqlCommand
        Dim orderClause As String = MapSortColumn(sortKey)
        Dim sql As String = "SELECT CustomerId, LastName, Email FROM dbo.Customers " &
                            "WHERE TenantId = @TenantId AND LastName LIKE @Search " &
                            "ORDER BY " & orderClause & ";"

        Dim cmd As New SqlCommand(sql, conn)
        cmd.Parameters.Add("@TenantId", SqlDbType.UniqueIdentifier).Value = tenantId
        cmd.Parameters.Add("@Search", SqlDbType.NVarChar, 100).Value = "%" & If(search, String.Empty).Trim() & "%"
        Return cmd
    End Function
End Class
```
