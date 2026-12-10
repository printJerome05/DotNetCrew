Option Strict On
Option Explicit On
Option Infer On

Namespace Invoicing.WinForms

    <Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
    Partial Public Class FrmInvoice
        Inherits System.Windows.Forms.Form

        <System.Diagnostics.DebuggerNonUserCode()>
        Protected Overrides Sub Dispose(ByVal disposing As Boolean)
            Try
                If disposing AndAlso components IsNot Nothing Then
                    components.Dispose()
                End If
            Finally
                MyBase.Dispose(disposing)
            End Try
        End Sub

        Private components As System.ComponentModel.IContainer

        <System.Diagnostics.DebuggerStepThrough()>
        Private Sub InitializeComponent()
            Me.components = New System.ComponentModel.Container()
            Me.tlpMain = New System.Windows.Forms.TableLayoutPanel()
            Me.lblInvoiceNumber = New System.Windows.Forms.Label()
            Me.txtInvoiceNumber = New System.Windows.Forms.TextBox()
            Me.lblCustomer = New System.Windows.Forms.Label()
            Me.cboCustomer = New System.Windows.Forms.ComboBox()
            Me.lblInvoiceDate = New System.Windows.Forms.Label()
            Me.dtpInvoiceDate = New System.Windows.Forms.DateTimePicker()
            Me.lblAmount = New System.Windows.Forms.Label()
            Me.txtAmount = New System.Windows.Forms.TextBox()
            Me.lblTaxRate = New System.Windows.Forms.Label()
            Me.txtTaxRate = New System.Windows.Forms.TextBox()
            Me.lblTotal = New System.Windows.Forms.Label()
            Me.lblTotalValue = New System.Windows.Forms.Label()
            Me.lblNotes = New System.Windows.Forms.Label()
            Me.txtNotes = New System.Windows.Forms.TextBox()
            Me.flpButtons = New System.Windows.Forms.FlowLayoutPanel()
            Me.btnSave = New System.Windows.Forms.Button()
            Me.btnCancel = New System.Windows.Forms.Button()
            Me.statusStrip = New System.Windows.Forms.StatusStrip()
            Me.lblStatus = New System.Windows.Forms.ToolStripStatusLabel()
            Me.prgBusy = New System.Windows.Forms.ToolStripProgressBar()
            Me.errorProvider = New System.Windows.Forms.ErrorProvider(Me.components)
            Me.tlpMain.SuspendLayout()
            Me.flpButtons.SuspendLayout()
            Me.statusStrip.SuspendLayout()
            CType(Me.errorProvider, System.ComponentModel.ISupportInitialize).BeginInit()
            Me.SuspendLayout()
            '
            'tlpMain
            '
            Me.tlpMain.ColumnCount = 2
            Me.tlpMain.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 130.0!))
            Me.tlpMain.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
            Me.tlpMain.Controls.Add(Me.lblInvoiceNumber, 0, 0)
            Me.tlpMain.Controls.Add(Me.txtInvoiceNumber, 1, 0)
            Me.tlpMain.Controls.Add(Me.lblCustomer, 0, 1)
            Me.tlpMain.Controls.Add(Me.cboCustomer, 1, 1)
            Me.tlpMain.Controls.Add(Me.lblInvoiceDate, 0, 2)
            Me.tlpMain.Controls.Add(Me.dtpInvoiceDate, 1, 2)
            Me.tlpMain.Controls.Add(Me.lblAmount, 0, 3)
            Me.tlpMain.Controls.Add(Me.txtAmount, 1, 3)
            Me.tlpMain.Controls.Add(Me.lblTaxRate, 0, 4)
            Me.tlpMain.Controls.Add(Me.txtTaxRate, 1, 4)
            Me.tlpMain.Controls.Add(Me.lblTotal, 0, 5)
            Me.tlpMain.Controls.Add(Me.lblTotalValue, 1, 5)
            Me.tlpMain.Controls.Add(Me.lblNotes, 0, 6)
            Me.tlpMain.Controls.Add(Me.txtNotes, 1, 6)
            Me.tlpMain.Controls.Add(Me.flpButtons, 1, 7)
            Me.tlpMain.Dock = System.Windows.Forms.DockStyle.Fill
            Me.tlpMain.Location = New System.Drawing.Point(0, 0)
            Me.tlpMain.Name = "tlpMain"
            Me.tlpMain.Padding = New System.Windows.Forms.Padding(12, 12, 24, 12)
            Me.tlpMain.RowCount = 8
            Me.tlpMain.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpMain.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpMain.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpMain.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpMain.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpMain.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpMain.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
            Me.tlpMain.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpMain.Size = New System.Drawing.Size(520, 380)
            Me.tlpMain.TabIndex = 0
            '
            'lblInvoiceNumber
            '
            Me.lblInvoiceNumber.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblInvoiceNumber.AutoSize = True
            Me.lblInvoiceNumber.Location = New System.Drawing.Point(15, 20)
            Me.lblInvoiceNumber.Name = "lblInvoiceNumber"
            Me.lblInvoiceNumber.Size = New System.Drawing.Size(92, 15)
            Me.lblInvoiceNumber.TabIndex = 0
            Me.lblInvoiceNumber.Text = "Invoice Number:"
            '
            'txtInvoiceNumber
            '
            Me.txtInvoiceNumber.Anchor = CType((System.Windows.Forms.AnchorStyles.Left Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
            Me.txtInvoiceNumber.Location = New System.Drawing.Point(145, 16)
            Me.txtInvoiceNumber.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.txtInvoiceNumber.MaxLength = 50
            Me.txtInvoiceNumber.Name = "txtInvoiceNumber"
            Me.txtInvoiceNumber.Size = New System.Drawing.Size(348, 23)
            Me.txtInvoiceNumber.TabIndex = 1
            '
            'lblCustomer
            '
            Me.lblCustomer.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblCustomer.AutoSize = True
            Me.lblCustomer.Location = New System.Drawing.Point(15, 51)
            Me.lblCustomer.Name = "lblCustomer"
            Me.lblCustomer.Size = New System.Drawing.Size(62, 15)
            Me.lblCustomer.TabIndex = 2
            Me.lblCustomer.Text = "Customer:"
            '
            'cboCustomer
            '
            Me.cboCustomer.Anchor = CType((System.Windows.Forms.AnchorStyles.Left Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
            Me.cboCustomer.AutoCompleteMode = System.Windows.Forms.AutoCompleteMode.SuggestAppend
            Me.cboCustomer.AutoCompleteSource = System.Windows.Forms.AutoCompleteSource.ListItems
            Me.cboCustomer.FormattingEnabled = True
            Me.cboCustomer.Location = New System.Drawing.Point(145, 47)
            Me.cboCustomer.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.cboCustomer.MaxLength = 200
            Me.cboCustomer.Name = "cboCustomer"
            Me.cboCustomer.Size = New System.Drawing.Size(348, 23)
            Me.cboCustomer.TabIndex = 3
            '
            'lblInvoiceDate
            '
            Me.lblInvoiceDate.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblInvoiceDate.AutoSize = True
            Me.lblInvoiceDate.Location = New System.Drawing.Point(15, 82)
            Me.lblInvoiceDate.Name = "lblInvoiceDate"
            Me.lblInvoiceDate.Size = New System.Drawing.Size(75, 15)
            Me.lblInvoiceDate.TabIndex = 4
            Me.lblInvoiceDate.Text = "Invoice Date:"
            '
            'dtpInvoiceDate
            '
            Me.dtpInvoiceDate.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.dtpInvoiceDate.Format = System.Windows.Forms.DateTimePickerFormat.[Short]
            Me.dtpInvoiceDate.Location = New System.Drawing.Point(145, 78)
            Me.dtpInvoiceDate.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.dtpInvoiceDate.Name = "dtpInvoiceDate"
            Me.dtpInvoiceDate.Size = New System.Drawing.Size(160, 23)
            Me.dtpInvoiceDate.TabIndex = 5
            '
            'lblAmount
            '
            Me.lblAmount.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblAmount.AutoSize = True
            Me.lblAmount.Location = New System.Drawing.Point(15, 113)
            Me.lblAmount.Name = "lblAmount"
            Me.lblAmount.Size = New System.Drawing.Size(57, 15)
            Me.lblAmount.TabIndex = 6
            Me.lblAmount.Text = "SubTotal:"
            '
            'txtAmount
            '
            Me.txtAmount.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.txtAmount.Location = New System.Drawing.Point(145, 109)
            Me.txtAmount.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.txtAmount.Name = "txtAmount"
            Me.txtAmount.Size = New System.Drawing.Size(160, 23)
            Me.txtAmount.TabIndex = 7
            Me.txtAmount.TextAlign = System.Windows.Forms.HorizontalAlignment.Right
            '
            'lblTaxRate
            '
            Me.lblTaxRate.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblTaxRate.AutoSize = True
            Me.lblTaxRate.Location = New System.Drawing.Point(15, 144)
            Me.lblTaxRate.Name = "lblTaxRate"
            Me.lblTaxRate.Size = New System.Drawing.Size(74, 15)
            Me.lblTaxRate.TabIndex = 8
            Me.lblTaxRate.Text = "Tax Rate (%):"
            '
            'txtTaxRate
            '
            Me.txtTaxRate.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.txtTaxRate.Location = New System.Drawing.Point(145, 140)
            Me.txtTaxRate.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.txtTaxRate.Name = "txtTaxRate"
            Me.txtTaxRate.Size = New System.Drawing.Size(160, 23)
            Me.txtTaxRate.TabIndex = 9
            Me.txtTaxRate.Text = "0"
            Me.txtTaxRate.TextAlign = System.Windows.Forms.HorizontalAlignment.Right
            '
            'lblTotal
            '
            Me.lblTotal.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblTotal.AutoSize = True
            Me.lblTotal.Location = New System.Drawing.Point(15, 173)
            Me.lblTotal.Name = "lblTotal"
            Me.lblTotal.Size = New System.Drawing.Size(81, 15)
            Me.lblTotal.TabIndex = 10
            Me.lblTotal.Text = "Total Amount:"
            '
            'lblTotalValue
            '
            Me.lblTotalValue.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblTotalValue.AutoSize = True
            Me.lblTotalValue.Font = New System.Drawing.Font("Segoe UI", 9.0!, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point)
            Me.lblTotalValue.Location = New System.Drawing.Point(145, 173)
            Me.lblTotalValue.Margin = New System.Windows.Forms.Padding(3, 6, 3, 6)
            Me.lblTotalValue.Name = "lblTotalValue"
            Me.lblTotalValue.Size = New System.Drawing.Size(39, 15)
            Me.lblTotalValue.TabIndex = 11
            Me.lblTotalValue.Text = "$0.00"
            '
            'lblNotes
            '
            Me.lblNotes.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left), System.Windows.Forms.AnchorStyles)
            Me.lblNotes.AutoSize = True
            Me.lblNotes.Location = New System.Drawing.Point(15, 200)
            Me.lblNotes.Margin = New System.Windows.Forms.Padding(3, 6, 3, 0)
            Me.lblNotes.Name = "lblNotes"
            Me.lblNotes.Size = New System.Drawing.Size(41, 15)
            Me.lblNotes.TabIndex = 12
            Me.lblNotes.Text = "Notes:"
            '
            'txtNotes
            '
            Me.txtNotes.Anchor = CType((((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Bottom) Or System.Windows.Forms.AnchorStyles.Left) Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
            Me.txtNotes.Location = New System.Drawing.Point(145, 198)
            Me.txtNotes.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.txtNotes.MaxLength = 1000
            Me.txtNotes.Multiline = True
            Me.txtNotes.Name = "txtNotes"
            Me.txtNotes.ScrollBars = System.Windows.Forms.ScrollBars.Vertical
            Me.txtNotes.Size = New System.Drawing.Size(348, 120)
            Me.txtNotes.TabIndex = 13
            '
            'flpButtons
            '
            Me.flpButtons.Anchor = System.Windows.Forms.AnchorStyles.Right
            Me.flpButtons.AutoSize = True
            Me.flpButtons.Controls.Add(Me.btnSave)
            Me.flpButtons.Controls.Add(Me.btnCancel)
            Me.flpButtons.FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight
            Me.flpButtons.Location = New System.Drawing.Point(299, 326)
            Me.flpButtons.Margin = New System.Windows.Forms.Padding(3, 6, 3, 3)
            Me.flpButtons.Name = "flpButtons"
            Me.flpButtons.Size = New System.Drawing.Size(194, 36)
            Me.flpButtons.TabIndex = 14
            Me.flpButtons.WrapContents = False
            '
            'btnSave
            '
            Me.btnSave.Location = New System.Drawing.Point(3, 3)
            Me.btnSave.Name = "btnSave"
            Me.btnSave.Size = New System.Drawing.Size(90, 30)
            Me.btnSave.TabIndex = 0
            Me.btnSave.Text = "&Save"
            Me.btnSave.UseVisualStyleBackColor = True
            '
            'btnCancel
            '
            Me.btnCancel.Location = New System.Drawing.Point(99, 3)
            Me.btnCancel.Name = "btnCancel"
            Me.btnCancel.Size = New System.Drawing.Size(90, 30)
            Me.btnCancel.TabIndex = 1
            Me.btnCancel.Text = "&Close"
            Me.btnCancel.UseVisualStyleBackColor = True
            '
            'statusStrip
            '
            Me.statusStrip.Items.AddRange(New System.Windows.Forms.ToolStripItem() {Me.lblStatus, Me.prgBusy})
            Me.statusStrip.Location = New System.Drawing.Point(0, 380)
            Me.statusStrip.Name = "statusStrip"
            Me.statusStrip.Size = New System.Drawing.Size(520, 22)
            Me.statusStrip.TabIndex = 1
            '
            'lblStatus
            '
            Me.lblStatus.Name = "lblStatus"
            Me.lblStatus.Size = New System.Drawing.Size(505, 17)
            Me.lblStatus.Spring = True
            Me.lblStatus.Text = "Ready."
            Me.lblStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft
            '
            'prgBusy
            '
            Me.prgBusy.MarqueeAnimationSpeed = 30
            Me.prgBusy.Name = "prgBusy"
            Me.prgBusy.Size = New System.Drawing.Size(100, 16)
            Me.prgBusy.Style = System.Windows.Forms.ProgressBarStyle.Marquee
            Me.prgBusy.Visible = False
            '
            'errorProvider
            '
            Me.errorProvider.BlinkStyle = System.Windows.Forms.ErrorBlinkStyle.NeverBlink
            Me.errorProvider.ContainerControl = Me
            '
            'FrmInvoice
            '
            Me.AcceptButton = Me.btnSave
            Me.AutoScaleDimensions = New System.Drawing.SizeF(96.0!, 96.0!)
            Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
            Me.CancelButton = Me.btnCancel
            Me.ClientSize = New System.Drawing.Size(520, 402)
            Me.Controls.Add(Me.tlpMain)
            Me.Controls.Add(Me.statusStrip)
            Me.MinimumSize = New System.Drawing.Size(460, 380)
            Me.Name = "FrmInvoice"
            Me.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent
            Me.Text = "Invoice Entry"
            Me.tlpMain.ResumeLayout(False)
            Me.tlpMain.PerformLayout()
            Me.flpButtons.ResumeLayout(False)
            Me.statusStrip.ResumeLayout(False)
            Me.statusStrip.PerformLayout()
            CType(Me.errorProvider, System.ComponentModel.ISupportInitialize).EndInit()
            Me.ResumeLayout(False)
            Me.PerformLayout()
        End Sub

        Friend WithEvents tlpMain As System.Windows.Forms.TableLayoutPanel
        Friend WithEvents lblInvoiceNumber As System.Windows.Forms.Label
        Friend WithEvents txtInvoiceNumber As System.Windows.Forms.TextBox
        Friend WithEvents lblCustomer As System.Windows.Forms.Label
        Friend WithEvents cboCustomer As System.Windows.Forms.ComboBox
        Friend WithEvents lblInvoiceDate As System.Windows.Forms.Label
        Friend WithEvents dtpInvoiceDate As System.Windows.Forms.DateTimePicker
        Friend WithEvents lblAmount As System.Windows.Forms.Label
        Friend WithEvents txtAmount As System.Windows.Forms.TextBox
        Friend WithEvents lblTaxRate As System.Windows.Forms.Label
        Friend WithEvents txtTaxRate As System.Windows.Forms.TextBox
        Friend WithEvents lblTotal As System.Windows.Forms.Label
        Friend WithEvents lblTotalValue As System.Windows.Forms.Label
        Friend WithEvents lblNotes As System.Windows.Forms.Label
        Friend WithEvents txtNotes As System.Windows.Forms.TextBox
        Friend WithEvents flpButtons As System.Windows.Forms.FlowLayoutPanel
        Friend WithEvents btnSave As System.Windows.Forms.Button
        Friend WithEvents btnCancel As System.Windows.Forms.Button
        Friend WithEvents statusStrip As System.Windows.Forms.StatusStrip
        Friend WithEvents lblStatus As System.Windows.Forms.ToolStripStatusLabel
        Friend WithEvents prgBusy As System.Windows.Forms.ToolStripProgressBar
        Friend WithEvents errorProvider As System.Windows.Forms.ErrorProvider

    End Class

End Namespace
