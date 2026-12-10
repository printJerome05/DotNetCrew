Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.Globalization
Imports System.Threading
Imports System.Threading.Tasks

Namespace Invoicing.WinForms

    ''' <summary>
    ''' MVP Presenter coordinating invoice validation, asynchronous loading, and saving.
    ''' Eliminates On Error Resume Next, IIf(), Application.DoEvents(), and UI-coupled SQL.
    ''' </summary>
    Public NotInheritable Class InvoicePresenter
        Implements IDisposable

        Private Const MaxInvoiceNumberLength As Integer = 50
        Private Const MaxCustomerNameLength As Integer = 200
        Private Const MaxNotesLength As Integer = 1000

        Private ReadOnly _view As IInvoiceView
        Private ReadOnly _repository As IInvoiceRepository
        Private _operationCts As CancellationTokenSource
        Private _isBusy As Boolean
        Private _disposed As Boolean

        Public Sub New(view As IInvoiceView, repository As IInvoiceRepository)
            If view Is Nothing Then
                Throw New ArgumentNullException(NameOf(view))
            End If

            If repository Is Nothing Then
                Throw New ArgumentNullException(NameOf(repository))
            End If

            _view = view
            _repository = repository

            AddHandler _view.ViewLoaded, AddressOf OnViewLoaded
            AddHandler _view.SaveRequested, AddressOf OnSaveRequested
            AddHandler _view.CancelRequested, AddressOf OnCancelRequested
        End Sub

        Private Async Sub OnViewLoaded(sender As Object, e As EventArgs)
            Try
                Await InitializeAsync()
            Catch ex As Exception
                If Not _disposed Then
                    _view.StatusMessage = "Initialization failed."
                    _view.ShowErrorMessage("Load Error", "Unable to initialize the invoice form: " & ex.Message)
                End If
            End Try
        End Sub

        Private Async Sub OnSaveRequested(sender As Object, e As EventArgs)
            Try
                Await SaveAsync()
            Catch ex As Exception
                If Not _disposed Then
                    _view.StatusMessage = "Save failed."
                    _view.ShowErrorMessage("Save Error", "An unexpected error occurred while saving the invoice: " & ex.Message)
                End If
            End Try
        End Sub

        Private Sub OnCancelRequested(sender As Object, e As EventArgs)
            If _disposed Then
                Return
            End If

            If _isBusy Then
                CancelPendingOperation()
                _view.StatusMessage = "Canceling operation..."
            Else
                _view.CloseView()
            End If
        End Sub

        ''' <summary>
        ''' Loads customer lookup data and the next invoice number asynchronously after form load
        ''' instead of querying the database inside InitializeComponent().
        ''' </summary>
        Public Async Function InitializeAsync() As Task
            If _disposed OrElse _isBusy Then
                Return
            End If

            Dim cts As CancellationTokenSource = BeginOperation("Loading invoice data...")

            Try
                Dim customersTask = _repository.GetActiveCustomerNamesAsync(cts.Token)
                Dim nextNumberTask = _repository.GetNextInvoiceNumberAsync(cts.Token)

                Await Task.WhenAll(customersTask, nextNumberTask)

                If _disposed Then
                    Return
                End If

                Dim customers = Await customersTask
                Dim nextNumber = Await nextNumberTask

                _view.SetAvailableCustomers(customers)
                _view.ResetInputs(nextNumber)
                _view.SetCalculatedTotal(0D.ToString("C2", CultureInfo.CurrentCulture))
                _view.StatusMessage = "Ready."
            Catch ex As OperationCanceledException
                If Not _disposed Then
                    _view.StatusMessage = "Loading canceled."
                End If
            Catch ex As Exception
                If Not _disposed Then
                    _view.StatusMessage = "Failed to load invoice data."
                    _view.ShowErrorMessage("Load Error", "Failed to load customer list or next invoice number: " & ex.Message)
                End If
            Finally
                EndOperation(cts)
            End Try
        End Function

        ''' <summary>
        ''' Validates user input and persists the invoice asynchronously without blocking the UI thread.
        ''' </summary>
        Public Async Function SaveAsync() As Task
            If _disposed OrElse _isBusy Then
                Return
            End If

            _view.ClearValidationErrors()

            Dim record As InvoiceRecord = Nothing
            If Not TryValidateAndBuildInvoice(record) Then
                _view.StatusMessage = "Please correct the highlighted validation errors."
                Return
            End If

            _view.SetCalculatedTotal(record.TotalAmount.ToString("C2", CultureInfo.CurrentCulture))

            Dim cts As CancellationTokenSource = BeginOperation("Saving invoice...")

            Try
                Dim newInvoiceId As Integer = Await _repository.SaveInvoiceAsync(record, cts.Token)
                Dim nextNumber As String = Await _repository.GetNextInvoiceNumberAsync(cts.Token)

                If _disposed Then
                    Return
                End If

                _view.ResetInputs(nextNumber)
                _view.SetCalculatedTotal(0D.ToString("C2", CultureInfo.CurrentCulture))
                _view.StatusMessage = String.Format(CultureInfo.CurrentCulture, "Invoice #{0} saved successfully.", newInvoiceId)
                _view.ShowInfoMessage(
                    "Invoice Saved",
                    String.Format(
                        CultureInfo.CurrentCulture,
                        "Invoice '{0}' for {1} was saved (ID: {2}).",
                        record.InvoiceNumber,
                        record.CustomerName,
                        newInvoiceId))
            Catch ex As OperationCanceledException
                If Not _disposed Then
                    _view.StatusMessage = "Save canceled."
                End If
            Catch ex As Exception
                If Not _disposed Then
                    _view.StatusMessage = "Failed to save invoice."
                    _view.ShowErrorMessage("Save Error", "Could not save the invoice: " & ex.Message)
                End If
            Finally
                EndOperation(cts)
            End Try
        End Function

        Public Sub CancelPendingOperation()
            Dim cts As CancellationTokenSource = _operationCts
            If cts IsNot Nothing AndAlso Not cts.IsCancellationRequested Then
                cts.Cancel()
            End If
        End Sub

        Private Function TryValidateAndBuildInvoice(ByRef invoice As InvoiceRecord) As Boolean
            invoice = Nothing
            Dim isValid As Boolean = True

            Dim invoiceNumber As String = If(_view.InvoiceNumber, String.Empty).Trim()
            If invoiceNumber.Length = 0 Then
                _view.SetFieldError(NameOf(IInvoiceView.InvoiceNumber), "Invoice number is required.")
                isValid = False
            ElseIf invoiceNumber.Length > MaxInvoiceNumberLength Then
                _view.SetFieldError(NameOf(IInvoiceView.InvoiceNumber), $"Invoice number cannot exceed {MaxInvoiceNumberLength} characters.")
                isValid = False
            End If

            Dim customerName As String = If(_view.CustomerName, String.Empty).Trim()
            If customerName.Length = 0 Then
                _view.SetFieldError(NameOf(IInvoiceView.CustomerName), "Customer name is required.")
                isValid = False
            ElseIf customerName.Length > MaxCustomerNameLength Then
                _view.SetFieldError(NameOf(IInvoiceView.CustomerName), $"Customer name cannot exceed {MaxCustomerNameLength} characters.")
                isValid = False
            End If

            Dim amountText As String = If(_view.AmountText, String.Empty).Trim()
            Dim subTotal As Decimal = 0D
            If Not Decimal.TryParse(amountText, NumberStyles.Number Or NumberStyles.AllowCurrencySymbol, CultureInfo.CurrentCulture, subTotal) OrElse subTotal <= 0D Then
                _view.SetFieldError(NameOf(IInvoiceView.AmountText), "Enter a valid amount greater than zero.")
                isValid = False
            End If

            Dim taxRateText As String = If(_view.TaxRateText, String.Empty).Trim()
            Dim taxPercent As Decimal = 0D
            If taxRateText.Length > 0 Then
                If Not Decimal.TryParse(taxRateText, NumberStyles.Number, CultureInfo.CurrentCulture, taxPercent) OrElse taxPercent < 0D OrElse taxPercent > 100D Then
                    _view.SetFieldError(NameOf(IInvoiceView.TaxRateText), "Tax rate must be a percentage between 0 and 100.")
                    isValid = False
                End If
            End If

            Dim notes As String = If(_view.Notes, String.Empty).Trim()
            If notes.Length > MaxNotesLength Then
                _view.SetFieldError(NameOf(IInvoiceView.Notes), $"Notes cannot exceed {MaxNotesLength} characters.")
                isValid = False
            End If

            If Not isValid Then
                Return False
            End If

            Dim normalizedSubTotal As Decimal = Math.Round(subTotal, 2, MidpointRounding.AwayFromZero)
            Dim taxRateFraction As Decimal = Math.Round(taxPercent / 100D, 4, MidpointRounding.AwayFromZero)
            Dim totalAmount As Decimal = Math.Round(normalizedSubTotal * (1D + taxRateFraction), 2, MidpointRounding.AwayFromZero)

            invoice = New InvoiceRecord With {
                .InvoiceNumber = invoiceNumber,
                .CustomerName = customerName,
                .InvoiceDate = _view.InvoiceDate.Date,
                .SubTotal = normalizedSubTotal,
                .TaxRate = taxRateFraction,
                .TotalAmount = totalAmount,
                .Notes = notes
            }

            Return True
        End Function

        Private Function BeginOperation(statusText As String) As CancellationTokenSource
            _isBusy = True
            _view.IsBusy = True
            _view.StatusMessage = statusText

            Dim cts As New CancellationTokenSource()
            _operationCts = cts
            Return cts
        End Function

        Private Sub EndOperation(cts As CancellationTokenSource)
            If Object.ReferenceEquals(_operationCts, cts) Then
                _operationCts = Nothing
            End If

            cts.Dispose()
            _isBusy = False

            If Not _disposed Then
                _view.IsBusy = False
            End If
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            If _disposed Then
                Return
            End If

            _disposed = True

            RemoveHandler _view.ViewLoaded, AddressOf OnViewLoaded
            RemoveHandler _view.SaveRequested, AddressOf OnSaveRequested
            RemoveHandler _view.CancelRequested, AddressOf OnCancelRequested

            CancelPendingOperation()
            If _operationCts IsNot Nothing Then
                _operationCts.Dispose()
                _operationCts = Nothing
            End If
        End Sub

    End Class

End Namespace
