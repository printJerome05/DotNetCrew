Option Strict On
Option Explicit On
Option Infer On

Imports System.Collections.Generic

Namespace Invoicing.Desktop

    ''' <summary>
    ''' Lightweight, CLS-compliant lookup DTO for populating the customer selector.
    ''' </summary>
    Public NotInheritable Class CustomerLookupItem
        Public Sub New(id As Integer, name As String)
            Me.Id = id
            Me.Name = If(name, String.Empty)
        End Sub

        Public ReadOnly Property Id As Integer
        Public ReadOnly Property Name As String

        Public Overrides Function ToString() As String
            Return Name
        End Function
    End Class

    ''' <summary>
    ''' Passive View contract for the Invoice Entry form.
    ''' Keeps UI framework types out of <see cref="InvoicePresenter"/> so presentation logic is unit-testable headless.
    ''' </summary>
    Public Interface IInvoiceView
        Property InvoiceNumber As String
        Property SelectedCustomerId As Integer?
        Property CustomerName As String
        Property InvoiceDate As Date
        Property Subtotal As Decimal
        Property TaxRate As Decimal
        Property TotalAmount As Decimal
        Property Notes As String
        Property IsBusy As Boolean

        Sub SetCustomers(customers As IReadOnlyList(Of CustomerLookupItem))
        Sub SetFieldError(fieldName As String, message As String)
        Sub ClearErrors()
        Sub ShowStatus(message As String)
        Sub ShowError(message As String)
        Sub CloseWithSuccess(savedInvoiceId As Integer)
    End Interface

End Namespace
