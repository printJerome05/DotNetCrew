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

Namespace Invoicing.WinForms

    ''' <summary>
    ''' Strongly typed invoice data model passed to the repository for persistence.
    ''' </summary>
    Public NotInheritable Class InvoiceRecord
        Public Property InvoiceId As Integer
        Public Property InvoiceNumber As String = String.Empty
        Public Property CustomerName As String = String.Empty
        Public Property InvoiceDate As DateTime
        Public Property SubTotal As Decimal
        Public Property TaxRate As Decimal
        Public Property TotalAmount As Decimal
        Public Property Notes As String = String.Empty
    End Class

    ''' <summary>
    ''' Repository abstraction for asynchronous invoice persistence and lookups.
    ''' </summary>
    Public Interface IInvoiceRepository
        Function GetActiveCustomerNamesAsync(cancellationToken As CancellationToken) As Task(Of IReadOnlyList(Of String))
        Function GetNextInvoiceNumberAsync(cancellationToken As CancellationToken) As Task(Of String)
        Function SaveInvoiceAsync(invoice As InvoiceRecord, cancellationToken As CancellationToken) As Task(Of Integer)
    End Interface

    ''' <summary>
    ''' Parameterized, asynchronous SQL Server repository for invoices.
    ''' Replaces legacy concatenated synchronous SQL statements.
    ''' </summary>
    Public NotInheritable Class SqlInvoiceRepository
        Implements IInvoiceRepository

        Private Const DefaultCommandTimeoutSeconds As Integer = 30
        Private ReadOnly _connectionString As String

        Public Sub New(connectionString As String)
            If String.IsNullOrWhiteSpace(connectionString) Then
                Throw New ArgumentException("A valid SQL connection string is required.", NameOf(connectionString))
            End If

            _connectionString = connectionString
        End Sub

        Public Async Function GetActiveCustomerNamesAsync(cancellationToken As CancellationToken) As Task(Of IReadOnlyList(Of String)) _
            Implements IInvoiceRepository.GetActiveCustomerNamesAsync

            Const sql As String =
                "SELECT CustomerName " &
                "FROM dbo.Customers " &
                "WHERE IsActive = @IsActive " &
                "ORDER BY CustomerName ASC;"

            Dim customers As New List(Of String)()

            Using connection As New SqlConnection(_connectionString)
                Await connection.OpenAsync(cancellationToken).ConfigureAwait(False)

                Using command As New SqlCommand(sql, connection)
                    command.CommandType = CommandType.Text
                    command.CommandTimeout = DefaultCommandTimeoutSeconds
                    command.Parameters.Add("@IsActive", SqlDbType.Bit).Value = True

                    Using reader As SqlDataReader = Await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(False)
                        While Await reader.ReadAsync(cancellationToken).ConfigureAwait(False)
                            Dim name As String = If(reader.IsDBNull(0), String.Empty, reader.GetString(0).Trim())
                            If name.Length > 0 Then
                                customers.Add(name)
                            End If
                        End While
                    End Using
                End Using
            End Using

            Return customers
        End Function

        Public Async Function GetNextInvoiceNumberAsync(cancellationToken As CancellationToken) As Task(Of String) _
            Implements IInvoiceRepository.GetNextInvoiceNumberAsync

            Const sql As String = "SELECT ISNULL(MAX(InvoiceId), 0) + 1 FROM dbo.Invoices;"

            Using connection As New SqlConnection(_connectionString)
                Await connection.OpenAsync(cancellationToken).ConfigureAwait(False)

                Using command As New SqlCommand(sql, connection)
                    command.CommandType = CommandType.Text
                    command.CommandTimeout = DefaultCommandTimeoutSeconds

                    Dim scalarResult As Object = Await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(False)
                    Dim nextSequence As Integer = If(scalarResult Is Nothing OrElse scalarResult Is DBNull.Value,
                                                     1,
                                                     Convert.ToInt32(scalarResult, CultureInfo.InvariantCulture))

                    Return "INV-" & nextSequence.ToString("D6", CultureInfo.InvariantCulture)
                End Using
            End Using
        End Function

        Public Async Function SaveInvoiceAsync(invoice As InvoiceRecord, cancellationToken As CancellationToken) As Task(Of Integer) _
            Implements IInvoiceRepository.SaveInvoiceAsync

            If invoice Is Nothing Then
                Throw New ArgumentNullException(NameOf(invoice))
            End If

            Const sql As String =
                "INSERT INTO dbo.Invoices " &
                "    (InvoiceNumber, CustomerName, InvoiceDate, SubTotal, TaxRate, TotalAmount, Notes, CreatedUtc) " &
                "OUTPUT INSERTED.InvoiceId " &
                "VALUES " &
                "    (@InvoiceNumber, @CustomerName, @InvoiceDate, @SubTotal, @TaxRate, @TotalAmount, @Notes, SYSUTCDATETIME());"

            Using connection As New SqlConnection(_connectionString)
                Await connection.OpenAsync(cancellationToken).ConfigureAwait(False)

                Using transaction As SqlTransaction = connection.BeginTransaction(IsolationLevel.ReadCommitted)
                    Try
                        Using command As New SqlCommand(sql, connection, transaction)
                            command.CommandType = CommandType.Text
                            command.CommandTimeout = DefaultCommandTimeoutSeconds

                            command.Parameters.Add("@InvoiceNumber", SqlDbType.NVarChar, 50).Value = invoice.InvoiceNumber.Trim()
                            command.Parameters.Add("@CustomerName", SqlDbType.NVarChar, 200).Value = invoice.CustomerName.Trim()
                            command.Parameters.Add("@InvoiceDate", SqlDbType.Date).Value = invoice.InvoiceDate.Date

                            Dim subTotalParam As SqlParameter = command.Parameters.Add("@SubTotal", SqlDbType.Decimal)
                            subTotalParam.Precision = 18
                            subTotalParam.Scale = 2
                            subTotalParam.Value = invoice.SubTotal

                            Dim taxRateParam As SqlParameter = command.Parameters.Add("@TaxRate", SqlDbType.Decimal)
                            taxRateParam.Precision = 5
                            taxRateParam.Scale = 4
                            taxRateParam.Value = invoice.TaxRate

                            Dim totalParam As SqlParameter = command.Parameters.Add("@TotalAmount", SqlDbType.Decimal)
                            totalParam.Precision = 18
                            totalParam.Scale = 2
                            totalParam.Value = invoice.TotalAmount

                            Dim notesValue As Object = If(String.IsNullOrWhiteSpace(invoice.Notes),
                                                          DirectCast(DBNull.Value, Object),
                                                          invoice.Notes.Trim())
                            command.Parameters.Add("@Notes", SqlDbType.NVarChar, 1000).Value = notesValue

                            Dim insertedIdObj As Object = Await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(False)
                            If insertedIdObj Is Nothing OrElse insertedIdObj Is DBNull.Value Then
                                Throw New InvalidOperationException("Database did not return the created InvoiceId.")
                            End If

                            Dim insertedId As Integer = Convert.ToInt32(insertedIdObj, CultureInfo.InvariantCulture)
                            transaction.Commit()
                            Return insertedId
                        End Using
                    Catch
                        Try
                            transaction.Rollback()
                        Catch
                            ' Ignore secondary rollback errors so the original exception is preserved.
                        End Try

                        Throw
                    End Try
                End Using
            End Using
        End Function

    End Class

End Namespace
