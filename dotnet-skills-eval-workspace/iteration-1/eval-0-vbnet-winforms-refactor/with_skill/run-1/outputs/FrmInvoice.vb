Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.Collections.Generic
Imports System.ComponentModel
Imports System.Globalization
Imports System.Threading
Imports System.Windows.Forms

Namespace Invoicing.Desktop

    ''' <summary>
    ''' Thin Passive-View WinForms code-behind for Invoice Entry.
    ''' Declared first in file so Visual Studio WinForms Designer recognizes and loads the surface reliably.
    ''' </summary>
    Partial Public Class FrmInvoice
        Implements IInvoiceView

        Private ReadOnly _presenter As InvoicePresenter
        Private ReadOnly _formCts As New CancellationTokenSource()
        Private _ctsDisposed As Boolean
        Private _totalAmount As Decimal
        Private _isBusy As Boolean
        Private _savedInvoiceId As Integer?

        ''' <summary>
        ''' Parameterless constructor strictly limited to InitializeComponent() for Visual Studio Designer support.
        ''' </summary>
        Public Sub New()
            InitializeComponent()
        End Sub

        ''' <summary>
        ''' Explicit DI constructor (replaces My.Forms default instances and inline SQL dependencies).
        ''' </summary>
        Public Sub New(repository As IInvoiceRepository)
            Me.New()

            If repository Is Nothing Then
                Throw New ArgumentNullException(NameOf(repository))
            End If

            _presenter = New InvoicePresenter(Me, repository)
        End Sub

        <Browsable(False)>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public ReadOnly Property SavedInvoiceId As Integer?
            Get
                Return _savedInvoiceId
            End Get
        End Property

        <Browsable(False)>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property InvoiceNumber As String Implements IInvoiceView.InvoiceNumber
            Get
                Return txtInvoiceNumber.Text
            End Get
            Set(value As String)
                RunOnUiThread(Sub() txtInvoiceNumber.Text = If(value, String.Empty))
            End Set
        End Property

        <Browsable(False)>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property SelectedCustomerId As Integer? Implements IInvoiceView.SelectedCustomerId
            Get
                Dim selected As CustomerLookupItem = TryCast(cboCustomer.SelectedItem, CustomerLookupItem)
                If selected IsNot Nothing AndAlso String.Equals(selected.Name, cboCustomer.Text.Trim(), StringComparison.OrdinalIgnoreCase) Then
                    Return selected.Id
                End If
                Return Nothing
            End Get
            Set(value As Integer?)
                RunOnUiThread(
                    Sub()
                        If Not value.HasValue Then
                            cboCustomer.SelectedIndex = -1
                            Return
                        End If

                        For i As Integer = 0 To cboCustomer.Items.Count - 1
                            Dim item As CustomerLookupItem = TryCast(cboCustomer.Items(i), CustomerLookupItem)
                            If item IsNot Nothing AndAlso item.Id = value.Value Then
                                cboCustomer.SelectedIndex = i
                                Return
                            End If
                        Next
                    End Sub)
            End Set
        End Property

        <Browsable(False)>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property CustomerName As String Implements IInvoiceView.CustomerName
            Get
                Return cboCustomer.Text
            End Get
            Set(value As String)
                RunOnUiThread(Sub() cboCustomer.Text = If(value, String.Empty))
            End Set
        End Property

        <Browsable(False)>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property InvoiceDate As Date Implements IInvoiceView.InvoiceDate
            Get
                Return dtpInvoiceDate.Value.Date
            End Get
            Set(value As Date)
                Dim safeDate As Date = If(value < dtpInvoiceDate.MinDate OrElse value > dtpInvoiceDate.MaxDate, Date.Today, value.Date)
                RunOnUiThread(Sub() dtpInvoiceDate.Value = safeDate)
            End Set
        End Property

        <Browsable(False)>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Subtotal As Decimal Implements IInvoiceView.Subtotal
            Get
                Return numSubtotal.Value
            End Get
            Set(value As Decimal)
                Dim clamped As Decimal = Math.Max(numSubtotal.Minimum, Math.Min(numSubtotal.Maximum, value))
                RunOnUiThread(Sub() numSubtotal.Value = clamped)
            End Set
        End Property

        <Browsable(False)>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property TaxRate As Decimal Implements IInvoiceView.TaxRate
            Get
                Return numTaxRate.Value
            End Get
            Set(value As Decimal)
                Dim clamped As Decimal = Math.Max(numTaxRate.Minimum, Math.Min(numTaxRate.Maximum, value))
                RunOnUiThread(Sub() numTaxRate.Value = clamped)
            End Set
        End Property

        <Browsable(False)>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property TotalAmount As Decimal Implements IInvoiceView.TotalAmount
            Get
                Return _totalAmount
            End Get
            Set(value As Decimal)
                _totalAmount = value
                RunOnUiThread(Sub() txtTotal.Text = value.ToString("N2", CultureInfo.CurrentCulture))
            End Set
        End Property

        <Browsable(False)>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property Notes As String Implements IInvoiceView.Notes
            Get
                Return txtNotes.Text
            End Get
            Set(value As String)
                RunOnUiThread(Sub() txtNotes.Text = If(value, String.Empty))
            End Set
        End Property

        <Browsable(False)>
        <DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)>
        Public Property IsBusy As Boolean Implements IInvoiceView.IsBusy
            Get
                Return _isBusy
            End Get
            Set(value As Boolean)
                _isBusy = value
                RunOnUiThread(
                    Sub()
                        txtInvoiceNumber.Enabled = Not value
                        cboCustomer.Enabled = Not value
                        dtpInvoiceDate.Enabled = Not value
                        numSubtotal.Enabled = Not value
                        numTaxRate.Enabled = Not value
                        txtNotes.Enabled = Not value
                        btnSave.Enabled = Not value
                        UseWaitCursor = value
                    End Sub)
            End Set
        End Property

        Public Sub SetCustomers(customers As IReadOnlyList(Of CustomerLookupItem)) Implements IInvoiceView.SetCustomers
            RunOnUiThread(
                Sub()
                    cboCustomer.BeginUpdate()
                    Try
                        cboCustomer.Items.Clear()
                        If customers IsNot Nothing Then
                            For Each item As CustomerLookupItem In customers
                                cboCustomer.Items.Add(item)
                            Next
                        End If
                    Finally
                        cboCustomer.EndUpdate()
                    End Try
                End Sub)
        End Sub

        Public Sub SetFieldError(fieldName As String, message As String) Implements IInvoiceView.SetFieldError
            RunOnUiThread(
                Sub()
                    Dim target As Control = ResolveControlForField(fieldName)
                    If target IsNot Nothing Then
                        errProvider.SetError(target, message)
                    End If
                End Sub)
        End Sub

        Public Sub ClearErrors() Implements IInvoiceView.ClearErrors
            RunOnUiThread(Sub() errProvider.Clear())
        End Sub

        Public Sub ShowStatus(message As String) Implements IInvoiceView.ShowStatus
            RunOnUiThread(Sub() lblStatus.Text = If(message, String.Empty))
        End Sub

        Public Sub ShowError(message As String) Implements IInvoiceView.ShowError
            RunOnUiThread(
                Sub()
                    lblStatus.Text = "Action failed."
                    MessageBox.Show(Me, If(message, "An unexpected error occurred."), Text, MessageBoxButtons.OK, MessageBoxIcon.Error)
                End Sub)
        End Sub

        Public Sub CloseWithSuccess(savedInvoiceId As Integer) Implements IInvoiceView.CloseWithSuccess
            RunOnUiThread(
                Sub()
                    _savedInvoiceId = savedInvoiceId
                    DialogResult = DialogResult.OK
                    Close()
                End Sub)
        End Sub

        Private Async Sub FrmInvoice_Load(sender As Object, e As EventArgs) Handles MyBase.Load
            If IsInDesignMode() OrElse _presenter Is Nothing Then
                Return
            End If

            Try
                Await _presenter.InitializeAsync(_formCts.Token)
            Catch ex As OperationCanceledException
                ' Form closed while initial customer lookup was in flight; exit cleanly.
            Catch ex As Exception
                If Not IsDisposed AndAlso Not Disposing Then
                    ShowError("Failed to initialize form: " & ex.Message)
                End If
            End Try
        End Sub

        Private Async Sub btnSave_Click(sender As Object, e As EventArgs) Handles btnSave.Click
            If IsInDesignMode() OrElse _presenter Is Nothing Then
                Return
            End If

            Try
                Await _presenter.SaveAsync(_formCts.Token)
            Catch ex As OperationCanceledException
                ' Form closed during save; ignore cancellation cleanly.
            Catch ex As Exception
                If Not IsDisposed AndAlso Not Disposing Then
                    ShowError("Unexpected error saving invoice: " & ex.Message)
                End If
            End Try
        End Sub

        Private Sub btnCancel_Click(sender As Object, e As EventArgs) Handles btnCancel.Click
            DialogResult = DialogResult.Cancel
            Close()
        End Sub

        Private Sub NumericInput_ValueChanged(sender As Object, e As EventArgs) Handles numSubtotal.ValueChanged, numTaxRate.ValueChanged
            If IsInDesignMode() OrElse _presenter Is Nothing Then
                Return
            End If

            _presenter.RecalculateTotal()
        End Sub

        Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
            If Not _ctsDisposed AndAlso Not _formCts.IsCancellationRequested Then
                _formCts.Cancel()
            End If
            MyBase.OnFormClosing(e)
        End Sub

        Private Sub OnDisposingManaged()
            If Not _ctsDisposed Then
                _ctsDisposed = True
                If Not _formCts.IsCancellationRequested Then
                    _formCts.Cancel()
                End If
                _formCts.Dispose()
            End If
        End Sub

        Private Function ResolveControlForField(fieldName As String) As Control
            Select Case fieldName
                Case NameOf(IInvoiceView.InvoiceNumber)
                    Return txtInvoiceNumber
                Case NameOf(IInvoiceView.CustomerName), NameOf(IInvoiceView.SelectedCustomerId)
                    Return cboCustomer
                Case NameOf(IInvoiceView.InvoiceDate)
                    Return dtpInvoiceDate
                Case NameOf(IInvoiceView.Subtotal)
                    Return numSubtotal
                Case NameOf(IInvoiceView.TaxRate)
                    Return numTaxRate
                Case NameOf(IInvoiceView.Notes)
                    Return txtNotes
                Case Else
                    Return Nothing
            End Select
        End Function

        Private Sub RunOnUiThread(action As Action)
            If action Is Nothing OrElse IsDisposed OrElse Disposing Then
                Return
            End If

            If InvokeRequired Then
                If IsHandleCreated Then
                    BeginInvoke(action)
                End If
            Else
                action()
            End If
        End Sub

        Private Function IsInDesignMode() As Boolean
            If LicenseManager.UsageMode = LicenseUsageMode.Designtime Then
                Return True
            End If

            Dim current As Control = Me
            While current IsNot Nothing
                If current.Site IsNot Nothing AndAlso current.Site.DesignMode Then
                    Return True
                End If
                current = current.Parent
            End While

            Return False
        End Function

    End Class

End Namespace
