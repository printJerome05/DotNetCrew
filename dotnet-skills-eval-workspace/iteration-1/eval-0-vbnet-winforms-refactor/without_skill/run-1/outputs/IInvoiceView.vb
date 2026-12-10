Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.Collections.Generic

Namespace Invoicing.WinForms

    ''' <summary>
    ''' Passive View contract for the invoice entry and save form.
    ''' Decouples WinForms UI controls from presentation and persistence logic.
    ''' </summary>
    Public Interface IInvoiceView

        Property CustomerName As String
        Property InvoiceNumber As String
        Property InvoiceDate As DateTime
        Property AmountText As String
        Property TaxRateText As String
        Property Notes As String
        Property IsBusy As Boolean
        Property StatusMessage As String

        Event ViewLoaded As EventHandler
        Event SaveRequested As EventHandler
        Event CancelRequested As EventHandler

        Sub SetAvailableCustomers(customers As IReadOnlyList(Of String))
        Sub SetCalculatedTotal(totalDisplay As String)
        Sub SetFieldError(fieldName As String, message As String)
        Sub ClearValidationErrors()
        Sub ShowInfoMessage(title As String, message As String)
        Sub ShowErrorMessage(title As String, message As String)
        Sub ResetInputs(nextInvoiceNumber As String)
        Sub CloseView()

    End Interface

End Namespace
