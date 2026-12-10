Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.Collections.Generic
Imports System.Windows.Forms

Namespace Invoicing.WinForms

    ''' <summary>
    ''' WinForms Passive View implementation for invoice entry.
    ''' Contains only UI binding and event forwarding; business logic and SQL live in the presenter and repository.
    ''' </summary>
    Partial Public Class FrmInvoice
        Implements IInvoiceView

        Private ReadOnly _presenter As InvoicePresenter
        Private _isBusy As Boolean

        ''' <summary>
        ''' Parameterless constructor required by the Visual Studio WinForms Designer.
        ''' </summary>
        Public Sub New()
            InitializeComponent()
            btnCancel.DialogResult = DialogResult.None
        End Sub

        ''' <summary>
        ''' Production constructor wiring the form to its MVP presenter and repository.
        ''' </summary>
        Public Sub New(repository As IInvoiceRepository)
            Me.New()

            If repository Is Nothing Then
                Throw New ArgumentNullException(NameOf(repository))
            End If

            _presenter = New InvoicePresenter(Me, repository)
        End Sub

        Public Event ViewLoaded As EventHandler Implements IInvoiceView.ViewLoaded
        Public Event SaveRequested As EventHandler Implements IInvoiceView.SaveRequested
        Public Event CancelRequested As EventHandler Implements IInvoiceView.CancelRequested

        Public Property CustomerName As String Implements IInvoiceView.CustomerName
            Get
                Return If(cboCustomer.Text, String.Empty)
            End Get
            Set(value As String)
                RunOnUiThread(Sub() cboCustomer.Text = If(value, String.Empty))
            End Set
        End Property

        Public Property InvoiceNumber As String Implements IInvoiceView.InvoiceNumber
            Get
                Return If(txtInvoiceNumber.Text, String.Empty)
            End Get
            Set(value As String)
                RunOnUiThread(Sub() txtInvoiceNumber.Text = If(value, String.Empty))
            End Set
        End Property

        Public Property InvoiceDate As DateTime Implements IInvoiceView.InvoiceDate
            Get
                Return dtpInvoiceDate.Value.Date
            End Get
            Set(value As DateTime)
                RunOnUiThread(Sub()
                                  Dim clamped As DateTime = value.Date
                                  If clamped < dtpInvoiceDate.MinDate Then
                                      clamped = dtpInvoiceDate.MinDate
                                  ElseIf clamped > dtpInvoiceDate.MaxDate Then
                                      clamped = dtpInvoiceDate.MaxDate
                                  End If
                                  dtpInvoiceDate.Value = clamped
                              End Sub)
            End Set
        End Property

        Public Property AmountText As String Implements IInvoiceView.AmountText
            Get
                Return If(txtAmount.Text, String.Empty)
            End Get
            Set(value As String)
                RunOnUiThread(Sub() txtAmount.Text = If(value, String.Empty))
            End Set
        End Property

        Public Property TaxRateText As String Implements IInvoiceView.TaxRateText
            Get
                Return If(txtTaxRate.Text, String.Empty)
            End Get
            Set(value As String)
                RunOnUiThread(Sub() txtTaxRate.Text = If(value, String.Empty))
            End Set
        End Property

        Public Property Notes As String Implements IInvoiceView.Notes
            Get
                Return If(txtNotes.Text, String.Empty)
            End Get
            Set(value As String)
                RunOnUiThread(Sub() txtNotes.Text = If(value, String.Empty))
            End Set
        End Property

        Public Property IsBusy As Boolean Implements IInvoiceView.IsBusy
            Get
                Return _isBusy
            End Get
            Set(value As Boolean)
                RunOnUiThread(Sub()
                                  _isBusy = value
                                  Dim controlsEnabled As Boolean = Not value

                                  txtInvoiceNumber.Enabled = controlsEnabled
                                  cboCustomer.Enabled = controlsEnabled
                                  dtpInvoiceDate.Enabled = controlsEnabled
                                  txtAmount.Enabled = controlsEnabled
                                  txtTaxRate.Enabled = controlsEnabled
                                  txtNotes.Enabled = controlsEnabled
                                  btnSave.Enabled = controlsEnabled

                                  btnCancel.Text = If(value, "&Cancel", "&Close")
                                  prgBusy.Visible = value
                                  Me.UseWaitCursor = value
                              End Sub)
            End Set
        End Property

        Public Property StatusMessage As String Implements IInvoiceView.StatusMessage
            Get
                Return If(lblStatus.Text, String.Empty)
            End Get
            Set(value As String)
                RunOnUiThread(Sub() lblStatus.Text = If(value, String.Empty))
            End Set
        End Property

        Public Sub SetAvailableCustomers(customers As IReadOnlyList(Of String)) Implements IInvoiceView.SetAvailableCustomers
            RunOnUiThread(Sub()
                              Dim currentText As String = If(cboCustomer.Text, String.Empty)
                              cboCustomer.BeginUpdate()
                              Try
                                  cboCustomer.Items.Clear()
                                  If customers IsNot Nothing Then
                                      For Each customer As String In customers
                                          cboCustomer.Items.Add(customer)
                                      Next
                                  End If
                                  cboCustomer.Text = currentText
                              Finally
                                  cboCustomer.EndUpdate()
                              End Try
                          End Sub)
        End Sub

        Public Sub SetCalculatedTotal(totalDisplay As String) Implements IInvoiceView.SetCalculatedTotal
            RunOnUiThread(Sub() lblTotalValue.Text = If(totalDisplay, String.Empty))
        End Sub

        Public Sub SetFieldError(fieldName As String, message As String) Implements IInvoiceView.SetFieldError
            RunOnUiThread(Sub()
                              Dim targetControl As Control = ResolveControlForField(fieldName)
                              If targetControl IsNot Nothing Then
                                  errorProvider.SetError(targetControl, If(message, String.Empty))
                              End If
                          End Sub)
        End Sub

        Public Sub ClearValidationErrors() Implements IInvoiceView.ClearValidationErrors
            RunOnUiThread(Sub() errorProvider.Clear())
        End Sub

        Public Sub ShowInfoMessage(title As String, message As String) Implements IInvoiceView.ShowInfoMessage
            RunOnUiThread(Sub() MessageBox.Show(Me, message, title, MessageBoxButtons.OK, MessageBoxIcon.Information))
        End Sub

        Public Sub ShowErrorMessage(title As String, message As String) Implements IInvoiceView.ShowErrorMessage
            RunOnUiThread(Sub() MessageBox.Show(Me, message, title, MessageBoxButtons.OK, MessageBoxIcon.Error))
        End Sub

        Public Sub ResetInputs(nextInvoiceNumber As String) Implements IInvoiceView.ResetInputs
            RunOnUiThread(Sub()
                              errorProvider.Clear()
                              txtInvoiceNumber.Text = If(nextInvoiceNumber, String.Empty)
                              cboCustomer.SelectedIndex = -1
                              cboCustomer.Text = String.Empty
                              dtpInvoiceDate.Value = DateTime.Today
                              txtAmount.Clear()
                              txtTaxRate.Text = "0"
                              txtNotes.Clear()
                              cboCustomer.Focus()
                          End Sub)
        End Sub

        Public Sub CloseView() Implements IInvoiceView.CloseView
            RunOnUiThread(Sub() Me.Close())
        End Sub

        Private Sub FrmInvoice_Load(sender As Object, e As EventArgs) Handles MyBase.Load
            RaiseEvent ViewLoaded(Me, EventArgs.Empty)
        End Sub

        Private Sub btnSave_Click(sender As Object, e As EventArgs) Handles btnSave.Click
            RaiseEvent SaveRequested(Me, EventArgs.Empty)
        End Sub

        Private Sub btnCancel_Click(sender As Object, e As EventArgs) Handles btnCancel.Click
            RaiseEvent CancelRequested(Me, EventArgs.Empty)
        End Sub

        Private Sub FrmInvoice_FormClosing(sender As Object, e As FormClosingEventArgs) Handles MyBase.FormClosing
            If _presenter IsNot Nothing Then
                _presenter.CancelPendingOperation()
                _presenter.Dispose()
            End If
        End Sub

        Private Function ResolveControlForField(fieldName As String) As Control
            Select Case fieldName
                Case NameOf(IInvoiceView.InvoiceNumber)
                    Return txtInvoiceNumber
                Case NameOf(IInvoiceView.CustomerName)
                    Return cboCustomer
                Case NameOf(IInvoiceView.InvoiceDate)
                    Return dtpInvoiceDate
                Case NameOf(IInvoiceView.AmountText)
                    Return txtAmount
                Case NameOf(IInvoiceView.TaxRateText)
                    Return txtTaxRate
                Case NameOf(IInvoiceView.Notes)
                    Return txtNotes
                Case Else
                    Return Nothing
            End Select
        End Function

        Private Sub RunOnUiThread(action As Action)
            If Me.IsDisposed Then
                Return
            End If

            If Me.InvokeRequired Then
                Me.BeginInvoke(action)
            Else
                action()
            End If
        End Sub

    End Class

End Namespace
