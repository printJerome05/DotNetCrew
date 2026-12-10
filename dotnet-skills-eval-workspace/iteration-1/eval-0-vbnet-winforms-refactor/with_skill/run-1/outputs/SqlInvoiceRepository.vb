Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.Collections.Generic
Imports System.Data
Imports System.Globalization
Imports System.Threading
Imports System.Threading.Tasks
Imports Microsoft.Data.SqlClient

Namespace Invoicing.Desktop

    ''' <summary>
    ''' Immutable request payload passed from <see cref="InvoicePresenter"/> to <see cref="IInvoiceRepository"/>.
    ''' </summary>
    Public NotInheritable Class SaveInvoiceRequest
        Public Sub New(
            invoiceNumber As String,
            customerId As Integer?,
            customerName As String,
            invoiceDate As Date,
            subtotal As Decimal,
            taxRate As Decimal,
            totalAmount As Decimal,
            notes As String)

            Me.InvoiceNumber = If(invoiceNumber, String.Empty)
            Me.CustomerId = customerId
            Me.CustomerName = If(customerName, String.Empty)
            Me.InvoiceDate = invoiceDate
            Me.Subtotal = subtotal
            Me.TaxRate = taxRate
            Me.TotalAmount = totalAmount
            Me.Notes = If(notes, String.Empty)
        End Sub

        Public ReadOnly Property InvoiceNumber As String
        Public ReadOnly Property CustomerId As Integer?
        Public ReadOnly Property CustomerName As String
        Public ReadOnly Property InvoiceDate As Date
        Public ReadOnly Property Subtotal As Decimal
        Public ReadOnly Property TaxRate As Decimal
        Public ReadOnly Property TotalAmount As Decimal
        Public ReadOnly Property Notes As String
    End Class

    ''' <summary>
    ''' Data-access seam for loading customers and persisting invoices asynchronously.
    ''' </summary>
    Public Interface IInvoiceRepository
        Function GetActiveCustomersAsync(cancellationToken As CancellationToken) As Task(Of IReadOnlyList(Of CustomerLookupItem))
        Function SaveInvoiceAsync(request As SaveInvoiceRequest, cancellationToken As CancellationToken) As Task(Of Integer)
    End Interface

    ''' <summary>
    ''' Parameterized, async ADO.NET SQL Server repository with deterministic resource disposal and explicit SQL types.
    ''' </summary>
    Public NotInheritable Class SqlInvoiceRepository
        Implements IInvoiceRepository

        Private Const SelectActiveCustomersSql As String = "
SELECT CustomerId, CustomerName
FROM dbo.Customers
WHERE IsActive = 1
ORDER BY CustomerName ASC;"

        Private Const InsertInvoiceSql As String = "
INSERT INTO dbo.Invoices
    (InvoiceNumber, CustomerId, CustomerName, InvoiceDate, Subtotal, TaxRate, TotalAmount, Notes, CreatedUtc)
OUTPUT INSERTED.InvoiceId
VALUES
    (@InvoiceNumber, @CustomerId, @CustomerName, @InvoiceDate, @Subtotal, @TaxRate, @TotalAmount, @Notes, SYSUTCDATETIME());"

        Private ReadOnly _connectionString As String

        Public Sub New(connectionString As String)
            If String.IsNullOrWhiteSpace(connectionString) Then
                Throw New ArgumentException("A non-empty SQL connection string is required.", NameOf(connectionString))
            End If

            _connectionString = connectionString
        End Sub

        Public Async Function GetActiveCustomersAsync(cancellationToken As CancellationToken) As Task(Of IReadOnlyList(Of CustomerLookupItem)) _
            Implements IInvoiceRepository.GetActiveCustomersAsync

            Dim results As New List(Of CustomerLookupItem)()

            Using connection As New SqlConnection(_connectionString)
                Await connection.OpenAsync(cancellationToken).ConfigureAwait(False)

                Using command As New SqlCommand(SelectActiveCustomersSql, connection)
                    command.CommandType = CommandType.Text

                    Using reader As SqlDataReader = Await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken).ConfigureAwait(False)
                        Dim idOrdinal As Integer = reader.GetOrdinal("CustomerId")
                        Dim nameOrdinal As Integer = reader.GetOrdinal("CustomerName")

                        While Await reader.ReadAsync(cancellationToken).ConfigureAwait(False)
                            Dim customerId As Integer = reader.GetInt32(idOrdinal)
                            Dim customerName As String = If(reader.IsDBNull(nameOrdinal), String.Empty, reader.GetString(nameOrdinal))
                            results.Add(New CustomerLookupItem(customerId, customerName))
                        End While
                    End Using
                End Using
            End Using

            Return results
        End Function

        Public Async Function SaveInvoiceAsync(request As SaveInvoiceRequest, cancellationToken As CancellationToken) As Task(Of Integer) _
            Implements IInvoiceRepository.SaveInvoiceAsync

            If request Is Nothing Then
                Throw New ArgumentNullException(NameOf(request))
            End If

            Using connection As New SqlConnection(_connectionString)
                Await connection.OpenAsync(cancellationToken).ConfigureAwait(False)

                Using transaction As SqlTransaction = connection.BeginTransaction(IsolationLevel.ReadCommitted)
                    Try
                        Using command As New SqlCommand(InsertInvoiceSql, connection, transaction)
                            command.CommandType = CommandType.Text

                            AddNVarCharParameter(command, "@InvoiceNumber", 50, request.InvoiceNumber)
                            AddNullableIntParameter(command, "@CustomerId", request.CustomerId)
                            AddNVarCharParameter(command, "@CustomerName", 200, request.CustomerName)

                            Dim dateParam As SqlParameter = command.Parameters.Add("@InvoiceDate", SqlDbType.Date)
                            dateParam.Value = request.InvoiceDate.Date

                            AddDecimalParameter(command, "@Subtotal", 18, 4, request.Subtotal)
                            AddDecimalParameter(command, "@TaxRate", 9, 4, request.TaxRate)
                            AddDecimalParameter(command, "@TotalAmount", 18, 4, request.TotalAmount)
                            AddNullableNVarCharParameter(command, "@Notes", 1000, request.Notes)

                            Dim scalarResult As Object = Await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(False)
                            If scalarResult Is Nothing OrElse Convert.IsDBNull(scalarResult) Then
                                Throw New InvalidOperationException("Database did not return a generated InvoiceId.")
                            End If

                            Dim invoiceId As Integer = Convert.ToInt32(scalarResult, CultureInfo.InvariantCulture)
                            transaction.Commit()
                            Return invoiceId
                        End Using
                    Catch
                        If transaction.Connection IsNot Nothing Then
                            transaction.Rollback()
                        End If
                        Throw
                    End Try
                End Using
            End Using
        End Function

        Private Shared Sub AddNVarCharParameter(command As SqlCommand, name As String, size As Integer, value As String)
            Dim param As SqlParameter = command.Parameters.Add(name, SqlDbType.NVarChar, size)
            param.Value = If(value, String.Empty)
        End Sub

        Private Shared Sub AddNullableNVarCharParameter(command As SqlCommand, name As String, size As Integer, value As String)
            Dim param As SqlParameter = command.Parameters.Add(name, SqlDbType.NVarChar, size)
            param.Value = If(String.IsNullOrWhiteSpace(value), CObj(DBNull.Value), value.Trim())
        End Sub

        Private Shared Sub AddNullableIntParameter(command As SqlCommand, name As String, value As Integer?)
            Dim param As SqlParameter = command.Parameters.Add(name, SqlDbType.Int)
            param.Value = If(value.HasValue, CObj(value.Value), DBNull.Value)
        End Sub

        Private Shared Sub AddDecimalParameter(command As SqlCommand, name As String, precision As Byte, scale As Byte, value As Decimal)
            Dim param As SqlParameter = command.Parameters.Add(name, SqlDbType.Decimal)
            param.Precision = precision
            param.Scale = scale
            param.Value = value
        End Sub
    End Class

End Namespace
