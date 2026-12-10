# Proven Patterns — `data-persistence-agent`

Battle-tested EF Core, Dapper, and ADO.NET patterns across C# and VB.NET.

## 1. EF Core + Dapper Sharing One Transaction (C#)
```csharp
await using var tx = await _db.Database.BeginTransactionAsync(ct);
var conn = _db.Database.GetDbConnection();
var dbTx = tx.GetDbTransaction();

var summary = await conn.QuerySingleAsync<OrderSummaryDto>(
    new CommandDefinition(
        "SELECT COUNT(*) AS LineCount, SUM(LineTotal) AS Total FROM dbo.OrderLines WHERE OrderId = @OrderId",
        new { OrderId = orderId },
        transaction: dbTx,
        cancellationToken: ct));

var order = await _db.Orders.FirstAsync(o => o.Id == orderId, ct);
order.MarkConfirmed(summary.Total);
await _db.SaveChangesAsync(ct);
await tx.CommitAsync(ct);
```

## 2. Typed Parameterized ADO.NET Command with `DBNull` Safety (VB.NET)
```vbnet
Using conn As New SqlConnection(_connectionString)
    Await conn.OpenAsync(ct).ConfigureAwait(False)
    Using cmd As New SqlCommand("SELECT Id, CustomerName, CreditLimit FROM dbo.Customers WHERE Code = @Code", conn)
        cmd.Parameters.Add("@Code", SqlDbType.NVarChar, 32).Value = code
        Using reader As SqlDataReader = Await cmd.ExecuteReaderAsync(ct).ConfigureAwait(False)
            If Await reader.ReadAsync(ct).ConfigureAwait(False) Then
                Dim limit As Decimal = If(reader.IsDBNull(2), 0D, reader.GetDecimal(2))
                Return New CustomerDto(reader.GetInt32(0), reader.GetString(1), limit)
            End If
        End Using
    End Using
End Using
```
