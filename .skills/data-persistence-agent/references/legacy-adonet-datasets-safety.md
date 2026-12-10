# Enterprise Legacy ADO.NET, `DataSet` / `DataTable` & `SqlBulkCopy` Safety Guide (C# & VB.NET)

## Table of Contents
1. [Deterministic Connection, Command & Reader Disposal](#1-deterministic-connection-command--reader-disposal)
2. [Why `AddWithValue` Hurts Production & How to Parameterize Properly](#2-why-addwithvalue-hurts-production--how-to-parameterize-properly)
3. [Bulletproof `SqlTransaction` Commit & Rollback Patterns](#3-bulletproof-sqltransaction-commit--rollback-patterns)
4. [`DBNull.Value` & Column-Ordinal Reading in C# and `Option Strict On` VB.NET](#4-dbnullvalue--column-ordinal-reading-in-c-and-option-strict-on-vbnet)
5. [`DataTable`, `DataSet` & `SqlDataAdapter` Optimization for WinForms](#5-datatable-dataset--sqldataadapter-optimization-for-winforms)
6. [High-Speed Batch Ingestion with `SqlBulkCopy`](#6-high-speed-batch-ingestion-with-sqlbulkcopy)

---

## 1. Deterministic Connection, Command & Reader Disposal

Failing to wrap `SqlConnection` (or `NpgsqlConnection`, `OracleConnection`, `OleDbConnection`) inside `using` / `Using` leaks pooled sockets until the `.NET` connection pool hits `Max Pool Size` (default `100`) and crashes every caller with:
> `InvalidOperationException: Timeout expired. The timeout period elapsed prior to obtaining a connection from the pool.`

- **Open Late, Close Early:** Instantiate and open the connection immediately before executing the command, and let `using` / `Using` return it to the connection pool immediately—never store an open `SqlConnection` on a WinForms `Form` field or singleton service!
- **Modern Driver Note:** In new or migrated projects (including `.NET Framework 4.7.2+` and `.NET 8/9/10`), prefer `Microsoft.Data.SqlClient` over frozen `System.Data.SqlClient` for TLS 1.3, Always Encrypted, and modern Entra ID auth support.

```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports System.Data
Imports Microsoft.Data.SqlClient
Imports System.Threading

Public NotInheritable Class InventoryStockRepository
    Private ReadOnly _connectionString As String

    Public Sub New(connectionString As String)
        If String.IsNullOrWhiteSpace(connectionString) Then
            Throw New ArgumentException("Connection string is required.", NameOf(connectionString))
        End If
        _connectionString = connectionString
    End Sub

    Public Async Function GetOnHandQuantityAsync(sku As String, ct As CancellationToken) As Task(Of Decimal)
        Const sql As String = "SELECT COALESCE(SUM(QtyOnHand), 0) FROM dbo.WarehouseBins WHERE Sku = @Sku;"

        Using conn As New SqlConnection(_connectionString),
              cmd As New SqlCommand(sql, conn)

            cmd.Parameters.Add("@Sku", SqlDbType.VarChar, 40).Value = sku
            Await conn.OpenAsync(ct).ConfigureAwait(False)

            Dim rawResult As Object = Await cmd.ExecuteScalarAsync(ct).ConfigureAwait(False)
            If rawResult Is Nothing OrElse Convert.IsDBNull(rawResult) Then
                Return 0D
            End If
            Return Convert.ToDecimal(rawResult, Globalization.CultureInfo.InvariantCulture)
        End Using
    End Function
End Class
```

---

## 2. Why `AddWithValue` Hurts Production & How to Parameterize Properly

`cmd.Parameters.AddWithValue("@Param", val)` causes three insidious production bugs:
1. **Plan Cache Bloat:** Passing `"ABC"` compiles a plan for `@Param NVARCHAR(3)`; passing `"ABCDEFG"` compiles a brand-new plan for `@Param NVARCHAR(7)`—evicting valuable execution plans from SQL Server RAM.
2. **Implicit Conversion Index Scans:** Strings default to Unicode `NVARCHAR`. Comparing `@Param NVARCHAR(20)` against an indexed `VARCHAR(20)` column forces `CONVERT_IMPLICIT` on every row in the index!
3. **`DateTime` & `Decimal` Precision Mismatches:** `.NET` `DateTime` maps to legacy `datetime` (`3.33ms` rounding!) instead of `datetime2(7)`, causing missed boundary rows or concurrency mismatches; `decimal` loses explicit scale metadata.

### Standard Typed Parameter Recipes

```csharp
// Strings: Always declare exact column length (or -1 for VARCHAR(MAX)/NVARCHAR(MAX))
cmd.Parameters.Add("@AccountCode", SqlDbType.VarChar, 25).Value = accountCode;
cmd.Parameters.Add("@Remarks", SqlDbType.NVarChar, 500).Value = (object?)remarks ?? DBNull.Value;

// Decimals: Always set Precision and Scale explicitly
SqlParameter unitPriceParam = cmd.Parameters.Add("@UnitPrice", SqlDbType.Decimal);
unitPriceParam.Precision = 19;
unitPriceParam.Scale = 4;
unitPriceParam.Value = unitPrice;

// Dates & Timestamps: Prefer DateTime2 / DateTimeOffset / Date over legacy DateTime
cmd.Parameters.Add("@EffectiveDate", SqlDbType.Date).Value = effectiveDate;
cmd.Parameters.Add("@ApprovedAtUtc", SqlDbType.DateTimeOffset).Value = approvedAtUtc;
```

---

## 3. Bulletproof `SqlTransaction` Commit & Rollback Patterns

When SQL Server aborts a batch server-side (for example, when `SET XACT_ABORT ON` triggers on a deadlock victim or command timeout), SQL Server rolls back the transaction automatically and sets `transaction.Connection` to `null` (`Nothing` in VB.NET)! Calling `tx.Rollback()` unconditionally inside a `catch` block then throws a secondary `InvalidOperationException` ("This SqlTransaction has completed; it is no longer usable"), masking the real SQL exception!

```csharp
await using var conn = new SqlConnection(_connectionString);
await conn.OpenAsync(ct);
await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

try
{
    await using (var debitCmd = new SqlCommand(debitSql, conn, tx))
    {
        debitCmd.Parameters.Add("@AccountId", SqlDbType.Int).Value = fromAccountId;
        AddMoneyParameter(debitCmd, "@Amount", transferAmount);
        await debitCmd.ExecuteNonQueryAsync(ct);
    }

    await using (var creditCmd = new SqlCommand(creditSql, conn, tx))
    {
        creditCmd.Parameters.Add("@AccountId", SqlDbType.Int).Value = toAccountId;
        AddMoneyParameter(creditCmd, "@Amount", transferAmount);
        await creditCmd.ExecuteNonQueryAsync(ct);
    }

    await tx.CommitAsync(ct);
}
catch
{
    // Guard tx.Connection != null before rolling back so server-aborted transactions never mask the root error!
    if (tx.Connection is not null)
    {
        await tx.RollbackAsync(CancellationToken.None);
    }
    throw;
}
```

In VB.NET (`net472`/`net48` synchronous or async):
```vbnet
Catch
    If tx IsNot Nothing AndAlso tx.Connection IsNot Nothing Then
        tx.Rollback()
    End If
    Throw
End Try
```

---

## 4. `DBNull.Value` & Column-Ordinal Reading in C# and `Option Strict On` VB.NET

Looking up column names by string inside a 50,000-row `While reader.Read()` loop (`reader("UnitPrice")`) hashes column strings on every cell and boxes value types as `Object`! Resolve column ordinals **once** before the loop using `reader.GetOrdinal(...)`:

```vbnet
Await Using reader As SqlDataReader = Await cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess, ct)
    Dim ordId As Integer = reader.GetOrdinal("InvoiceId")
    Dim ordCustomer As Integer = reader.GetOrdinal("CustomerName")
    Dim ordPaidDate As Integer = reader.GetOrdinal("PaidDate")
    Dim ordBalance As Integer = reader.GetOrdinal("Balance")

    While Await reader.ReadAsync(ct)
        Dim id As Integer = reader.GetInt32(ordId)
        Dim customer As String = reader.GetString(ordCustomer)
        Dim paidDate As Date? = If(reader.IsDBNull(ordPaidDate), DirectCast(Nothing, Date?), reader.GetDateTime(ordPaidDate))
        Dim balance As Decimal = reader.GetDecimal(ordBalance)
        results.Add(New InvoiceRowDto(id, customer, paidDate, balance))
    End While
End Using
```

> **VB.NET `If(a, b)` Ternary Trap with Nullable Value Types:** Under `Option Strict On`, `If(reader.IsDBNull(ord), Nothing, reader.GetDateTime(ord))` infers `Date` (`Date.MinValue = 0001-01-01`!) instead of `Date?` because `Nothing` converts to default `Date`! Always cast `DirectCast(Nothing, Date?)` or `New Date?()` on one branch so the ternary expression resolves to `Nullable(Of Date)`.

---

## 5. `DataTable`, `DataSet` & `SqlDataAdapter` Optimization for WinForms

Many WinForms line-of-business applications bind `BindingSource` -> `DataTable` -> `DataGridView`:
- **Never Select `SELECT *` into a Unbounded `DataTable`:** Enforce `TOP (@MaxRows)` + date/search filters so operators cannot accidentally pull 2 million ledger rows into client WinForms memory.
- **Avoid `SqlCommandBuilder` in Production:** `SqlCommandBuilder` issues extra `FMTONLY`/schema metadata queries, fails on joined views, and generates brittle concurrency predicates. Write explicit parameterized `InsertCommand`, `UpdateCommand` (checking `@Original_RowVersion`), and `DeleteCommand` on `SqlDataAdapter`.
- **Speed Up Programmatic `DataTable` Hydration:** Call `table.BeginLoadData()` before bulk row additions and `table.EndLoadData()` inside `Finally` to suspend index rebuilds and constraint checks until loading finishes.
- **Read-Only Reporting Grids:** If a `DataTable` is strictly read-only, load via `table.Load(reader)` or set `adapter.AcceptChangesDuringFill = False` when staging rows for transfer.

---

## 6. High-Speed Batch Ingestion with `SqlBulkCopy`

When inserting >500 rows (CSV imports, EDI feeds, nightly reconciliations), row-by-row `ExecuteNonQuery` inside a `for` loop is `20x–100x` slower than `SqlBulkCopy`:

```csharp
using var bulk = new SqlBulkCopy(
    connection: conn,
    copyOptions: SqlBulkCopyOptions.CheckConstraints | SqlBulkCopyOptions.FireTriggers,
    externalTransaction: tx)
{
    DestinationTableName = "dbo.StagingShipmentLines",
    BatchSize = 5000,
    BulkCopyTimeout = 120,
    EnableStreaming = true
};

// ALWAYS map columns explicitly by name! Positional mapping silently corrupts data when table column order changes!
bulk.ColumnMappings.Add("ShipmentNumber", "ShipmentNumber");
bulk.ColumnMappings.Add("Sku", "Sku");
bulk.ColumnMappings.Add("Quantity", "Quantity");
bulk.ColumnMappings.Add("UnitCost", "UnitCost");

await bulk.WriteToServerAsync(dataReader, ct);
```

- **Why `CheckConstraints | FireTriggers` Matters:** By default (`SqlBulkCopyOptions.Default`), `SqlBulkCopy` **skips `CHECK` and `FOREIGN KEY` constraints** (leaving them untrusted if permissions allow) and skips `AFTER INSERT` audit triggers! Enable them explicitly unless staging into an isolated raw landing table validated via a subsequent `MERGE`/stored procedure.
