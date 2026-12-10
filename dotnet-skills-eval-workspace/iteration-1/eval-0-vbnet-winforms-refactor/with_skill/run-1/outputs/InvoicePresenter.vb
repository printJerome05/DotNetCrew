Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.Collections.Generic
Imports System.Threading
Imports System.Threading.Tasks

Namespace Invoicing.Desktop

    ''' <summary>
    ''' Headless Passive-View MVP Presenter for the Invoice Entry workflow.
    ''' Contains zero references to System.Windows.Forms so all validation, totals, and persistence can be unit-tested directly.
    ''' </summary>
    Public NotInheritable Class InvoicePresenter
        Private ReadOnly _view As IInvoiceView
        Private ReadOnly _repository As IInvoiceRepository
        Private _isSaving As Boolean

        Public Sub New(view As IInvoiceView, repository As IInvoiceRepository)
            If view Is Nothing Then
                Throw New ArgumentNullException(NameOf(view))
            End If
            If repository Is Nothing Then
                Throw New ArgumentNullException(NameOf(repository))
            End If

            _view = view
            _repository = repository
        End Sub

        ''' <summary>
        ''' Loads customer lookup data asynchronously after the form finishes constructing
        ''' (replacing legacy database queries that previously executed inside InitializeComponent).
        ''' </summary>
        Public Async Function InitializeAsync(cancellationToken As CancellationToken) As Task
            _view.ClearErrors()
            _view.IsBusy = True
            _view.ShowStatus("Loading customers...")

            Try
                Dim customers As IReadOnlyList(Of CustomerLookupItem) = Await _repository.GetActiveCustomersAsync(cancellationToken)
                _view.SetCustomers(customers)

                If _view.InvoiceDate = Date.MinValue Then
                    _view.InvoiceDate = Date.Today
                End If

                RecalculateTotal()
                _view.ShowStatus(If(customers.Count = 0, "Ready (no active customers found).", $"Loaded {customers.Count} active customers."))
            Catch ex As OperationCanceledException
                Throw
            Catch ex As Exception
                _view.ShowError("Failed to load customer list: " & ex.Message)
            Finally
                _view.IsBusy = False
            End Try
        End Function

        ''' <summary>
        ''' Pure Decimal total calculation using short-circuit If() instead of legacy eager IIf().
        ''' </summary>
        Public Sub RecalculateTotal()
            Dim safeSubtotal As Decimal = If(_view.Subtotal < 0D, 0D, _view.Subtotal)
            Dim safeTaxRate As Decimal = If(_view.TaxRate < 0D, 0D, _view.TaxRate)
            Dim multiplier As Decimal = 1D + (safeTaxRate / 100D)
            _view.TotalAmount = Math.Round(safeSubtotal * multiplier, 2, MidpointRounding.AwayFromZero)
        End Sub

        ''' <summary>
        ''' Validates user input and saves the invoice asynchronously without Application.DoEvents() or On Error Resume Next.
        ''' </summary>
        Public Async Function SaveAsync(cancellationToken As CancellationToken) As Task
            If _isSaving Then
                Return
            End If

            _view.ClearErrors()
            RecalculateTotal()

            If Not ValidateInputs() Then
                _view.ShowStatus("Please correct the highlighted validation errors.")
                Return
            End If

            _isSaving = True
            _view.IsBusy = True
            _view.ShowStatus("Saving invoice...")

            Try
                Dim trimmedInvoiceNumber As String = _view.InvoiceNumber.Trim()
                Dim trimmedCustomerName As String = _view.CustomerName.Trim()
                Dim sanitizedNotes As String = If(String.IsNullOrWhiteSpace(_view.Notes), String.Empty, _view.Notes.Trim())

                Dim request As New SaveInvoiceRequest(
                    invoiceNumber:=trimmedInvoiceNumber,
                    customerId:=_view.SelectedCustomerId,
                    customerName:=trimmedCustomerName,
                    invoiceDate:=_view.InvoiceDate.Date,
                    subtotal:=_view.Subtotal,
                    taxRate:=_view.TaxRate,
                    totalAmount:=_view.TotalAmount,
                    notes:=sanitizedNotes)

                Dim savedInvoiceId As Integer = Await _repository.SaveInvoiceAsync(request, cancellationToken)
                _view.ShowStatus($"Invoice #{savedInvoiceId} saved successfully.")
                _view.CloseWithSuccess(savedInvoiceId)
            Catch ex As OperationCanceledException
                Throw
            Catch ex As Exception
                _view.ShowError("Unable to save invoice: " & ex.Message)
            Finally
                _isSaving = False
                _view.IsBusy = False
            End Try
        End Function

        Private Function ValidateInputs() As Boolean
            Dim isValid As Boolean = True

            If String.IsNullOrWhiteSpace(_view.InvoiceNumber) Then
                _view.SetFieldError(NameOf(IInvoiceView.InvoiceNumber), "Invoice number is required.")
                isValid = False
            ElseIf _view.InvoiceNumber.Trim().Length > 50 Then
                _view.SetFieldError(NameOf(IInvoiceView.InvoiceNumber), "Invoice number cannot exceed 50 characters.")
                isValid = False
            End If

            If String.IsNullOrWhiteSpace(_view.CustomerName) Then
                _view.SetFieldError(NameOf(IInvoiceView.CustomerName), "Customer name is required.")
                isValid = False
            ElseIf _view.CustomerName.Trim().Length > 200 Then
                _view.SetFieldError(NameOf(IInvoiceView.CustomerName), "Customer name cannot exceed 200 characters.")
                isValid = False
            End If

            If _view.Subtotal <= 0D Then
                _view.SetFieldError(NameOf(IInvoiceView.Subtotal), "Subtotal must be greater than zero.")
                isValid = False
            End If

            If _view.TaxRate < 0D OrElse _view.TaxRate > 100D Then
                _view.SetFieldError(NameOf(IInvoiceView.TaxRate), "Tax rate must be between 0% and 100%.")
                isValid = False
            End If

            Return isValid
        End Function
    End Class

End Namespace
