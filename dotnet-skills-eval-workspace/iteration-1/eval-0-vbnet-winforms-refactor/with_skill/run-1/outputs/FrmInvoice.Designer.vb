Option Strict On
Option Explicit On
Option Infer On

Namespace Invoicing.Desktop

    <Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
    Partial Class FrmInvoice
        Inherits System.Windows.Forms.Form

        'Form overrides dispose to clean up the component list.
        <System.Diagnostics.DebuggerNonUserCode()>
        Protected Overrides Sub Dispose(ByVal disposing As Boolean)
            Try
                If disposing Then
                    OnDisposingManaged()
                    If components IsNot Nothing Then
                        components.Dispose()
                    End If
                End If
            Finally
                MyBase.Dispose(disposing)
            End Try
        End Sub

        'Required by the Windows Form Designer
        Private components As System.ComponentModel.IContainer

        'NOTE: The following procedure is required by the Windows Form Designer
        'It can be modified using the Windows Form Designer.
        'Do not modify it using the code editor.
        <System.Diagnostics.DebuggerStepThrough()>
        Private Sub InitializeComponent()
            Me.components = New System.ComponentModel.Container()
            Me.tlpRoot = New System.Windows.Forms.TableLayoutPanel()
            Me.lblInvoiceNumber = New System.Windows.Forms.Label()
            Me.txtInvoiceNumber = New System.Windows.Forms.TextBox()
            Me.lblCustomer = New System.Windows.Forms.Label()
            Me.cboCustomer = New System.Windows.Forms.ComboBox()
            Me.lblInvoiceDate = New System.Windows.Forms.Label()
            Me.dtpInvoiceDate = New System.Windows.Forms.DateTimePicker()
            Me.lblSubtotal = New System.Windows.Forms.Label()
            Me.numSubtotal = New System.Windows.Forms.NumericUpDown()
            Me.lblTaxRate = New System.Windows.Forms.Label()
            Me.numTaxRate = New System.Windows.Forms.NumericUpDown()
            Me.lblTotal = New System.Windows.Forms.Label()
            Me.txtTotal = New System.Windows.Forms.TextBox()
            Me.lblNotes = New System.Windows.Forms.Label()
            Me.txtNotes = New System.Windows.Forms.TextBox()
            Me.lblStatus = New System.Windows.Forms.Label()
            Me.flpActions = New System.Windows.Forms.FlowLayoutPanel()
            Me.btnSave = New System.Windows.Forms.Button()
            Me.btnCancel = New System.Windows.Forms.Button()
            Me.errProvider = New System.Windows.Forms.ErrorProvider(Me.components)
            Me.tlpRoot.SuspendLayout()
            CType(Me.numSubtotal, System.ComponentModel.ISupportInitialize).BeginInit()
            CType(Me.numTaxRate, System.ComponentModel.ISupportInitialize).BeginInit()
            Me.flpActions.SuspendLayout()
            CType(Me.errProvider, System.ComponentModel.ISupportInitialize).BeginInit()
            Me.SuspendLayout()
            '
            'tlpRoot
            '
            Me.tlpRoot.ColumnCount = 2
            Me.tlpRoot.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpRoot.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
            Me.tlpRoot.Controls.Add(Me.lblInvoiceNumber, 0, 0)
            Me.tlpRoot.Controls.Add(Me.txtInvoiceNumber, 1, 0)
            Me.tlpRoot.Controls.Add(Me.lblCustomer, 0, 1)
            Me.tlpRoot.Controls.Add(Me.cboCustomer, 1, 1)
            Me.tlpRoot.Controls.Add(Me.lblInvoiceDate, 0, 2)
            Me.tlpRoot.Controls.Add(Me.dtpInvoiceDate, 1, 2)
            Me.tlpRoot.Controls.Add(Me.lblSubtotal, 0, 3)
            Me.tlpRoot.Controls.Add(Me.numSubtotal, 1, 3)
            Me.tlpRoot.Controls.Add(Me.lblTaxRate, 0, 4)
            Me.tlpRoot.Controls.Add(Me.numTaxRate, 1, 4)
            Me.tlpRoot.Controls.Add(Me.lblTotal, 0, 5)
            Me.tlpRoot.Controls.Add(Me.txtTotal, 1, 5)
            Me.tlpRoot.Controls.Add(Me.lblNotes, 0, 6)
            Me.tlpRoot.Controls.Add(Me.txtNotes, 1, 6)
            Me.tlpRoot.Controls.Add(Me.lblStatus, 0, 7)
            Me.tlpRoot.Controls.Add(Me.flpActions, 1, 7)
            Me.tlpRoot.Dock = System.Windows.Forms.DockStyle.Fill
            Me.tlpRoot.Location = New System.Drawing.Point(0, 0)
            Me.tlpRoot.Name = "tlpRoot"
            Me.tlpRoot.Padding = New System.Windows.Forms.Padding(12, 12, 24, 12)
            Me.tlpRoot.RowCount = 8
            Me.tlpRoot.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpRoot.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpRoot.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpRoot.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpRoot.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpRoot.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpRoot.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
            Me.tlpRoot.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.AutoSize))
            Me.tlpRoot.Size = New System.Drawing.Size(540, 360)
            Me.tlpRoot.TabIndex = 0
            '
            'lblInvoiceNumber
            '
            Me.lblInvoiceNumber.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblInvoiceNumber.AutoSize = True
            Me.lblInvoiceNumber.Location = New System.Drawing.Point(15, 20)
            Me.lblInvoiceNumber.Margin = New System.Windows.Forms.Padding(3, 6, 8, 6)
            Me.lblInvoiceNumber.Name = "lblInvoiceNumber"
            Me.lblInvoiceNumber.Size = New System.Drawing.Size(60, 15)
            Me.lblInvoiceNumber.TabIndex = 0
            Me.lblInvoiceNumber.Text = "&Invoice #:"
            '
            'txtInvoiceNumber
            '
            Me.txtInvoiceNumber.Dock = System.Windows.Forms.DockStyle.Fill
            Me.txtInvoiceNumber.Location = New System.Drawing.Point(110, 16)
            Me.txtInvoiceNumber.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.txtInvoiceNumber.MaxLength = 50
            Me.txtInvoiceNumber.Name = "txtInvoiceNumber"
            Me.txtInvoiceNumber.Size = New System.Drawing.Size(403, 23)
            Me.txtInvoiceNumber.TabIndex = 1
            '
            'lblCustomer
            '
            Me.lblCustomer.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblCustomer.AutoSize = True
            Me.lblCustomer.Location = New System.Drawing.Point(15, 51)
            Me.lblCustomer.Margin = New System.Windows.Forms.Padding(3, 6, 8, 6)
            Me.lblCustomer.Name = "lblCustomer"
            Me.lblCustomer.Size = New System.Drawing.Size(62, 15)
            Me.lblCustomer.TabIndex = 2
            Me.lblCustomer.Text = "&Customer:"
            '
            'cboCustomer
            '
            Me.cboCustomer.AutoCompleteMode = System.Windows.Forms.AutoCompleteMode.SuggestAppend
            Me.cboCustomer.AutoCompleteSource = System.Windows.Forms.AutoCompleteSource.ListItems
            Me.cboCustomer.Dock = System.Windows.Forms.DockStyle.Fill
            Me.cboCustomer.FormattingEnabled = True
            Me.cboCustomer.Location = New System.Drawing.Point(110, 47)
            Me.cboCustomer.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.cboCustomer.MaxLength = 200
            Me.cboCustomer.Name = "cboCustomer"
            Me.cboCustomer.Size = New System.Drawing.Size(403, 23)
            Me.cboCustomer.TabIndex = 3
            '
            'lblInvoiceDate
            '
            Me.lblInvoiceDate.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblInvoiceDate.AutoSize = True
            Me.lblInvoiceDate.Location = New System.Drawing.Point(15, 82)
            Me.lblInvoiceDate.Margin = New System.Windows.Forms.Padding(3, 6, 8, 6)
            Me.lblInvoiceDate.Name = "lblInvoiceDate"
            Me.lblInvoiceDate.Size = New System.Drawing.Size(74, 15)
            Me.lblInvoiceDate.TabIndex = 4
            Me.lblInvoiceDate.Text = "Invoice &Date:"
            '
            'dtpInvoiceDate
            '
            Me.dtpInvoiceDate.Dock = System.Windows.Forms.DockStyle.Fill
            Me.dtpInvoiceDate.Format = System.Windows.Forms.DateTimePickerFormat.Short
            Me.dtpInvoiceDate.Location = New System.Drawing.Point(110, 78)
            Me.dtpInvoiceDate.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.dtpInvoiceDate.Name = "dtpInvoiceDate"
            Me.dtpInvoiceDate.Size = New System.Drawing.Size(403, 23)
            Me.dtpInvoiceDate.TabIndex = 5
            '
            'lblSubtotal
            '
            Me.lblSubtotal.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblSubtotal.AutoSize = True
            Me.lblSubtotal.Location = New System.Drawing.Point(15, 113)
            Me.lblSubtotal.Margin = New System.Windows.Forms.Padding(3, 6, 8, 6)
            Me.lblSubtotal.Name = "lblSubtotal"
            Me.lblSubtotal.Size = New System.Drawing.Size(54, 15)
            Me.lblSubtotal.TabIndex = 6
            Me.lblSubtotal.Text = "&Subtotal:"
            '
            'numSubtotal
            '
            Me.numSubtotal.DecimalPlaces = 2
            Me.numSubtotal.Dock = System.Windows.Forms.DockStyle.Fill
            Me.numSubtotal.Location = New System.Drawing.Point(110, 109)
            Me.numSubtotal.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.numSubtotal.Maximum = New Decimal(New Integer() {100000000, 0, 0, 0})
            Me.numSubtotal.Name = "numSubtotal"
            Me.numSubtotal.Size = New System.Drawing.Size(403, 23)
            Me.numSubtotal.TabIndex = 7
            Me.numSubtotal.ThousandsSeparator = True
            '
            'lblTaxRate
            '
            Me.lblTaxRate.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblTaxRate.AutoSize = True
            Me.lblTaxRate.Location = New System.Drawing.Point(15, 144)
            Me.lblTaxRate.Margin = New System.Windows.Forms.Padding(3, 6, 8, 6)
            Me.lblTaxRate.Name = "lblTaxRate"
            Me.lblTaxRate.Size = New System.Drawing.Size(75, 15)
            Me.lblTaxRate.TabIndex = 8
            Me.lblTaxRate.Text = "&Tax Rate (%):"
            '
            'numTaxRate
            '
            Me.numTaxRate.DecimalPlaces = 2
            Me.numTaxRate.Dock = System.Windows.Forms.DockStyle.Fill
            Me.numTaxRate.Location = New System.Drawing.Point(110, 140)
            Me.numTaxRate.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.numTaxRate.Name = "numTaxRate"
            Me.numTaxRate.Size = New System.Drawing.Size(403, 23)
            Me.numTaxRate.TabIndex = 9
            '
            'lblTotal
            '
            Me.lblTotal.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblTotal.AutoSize = True
            Me.lblTotal.Location = New System.Drawing.Point(15, 175)
            Me.lblTotal.Margin = New System.Windows.Forms.Padding(3, 6, 8, 6)
            Me.lblTotal.Name = "lblTotal"
            Me.lblTotal.Size = New System.Drawing.Size(36, 15)
            Me.lblTotal.TabIndex = 10
            Me.lblTotal.Text = "T&otal:"
            '
            'txtTotal
            '
            Me.txtTotal.Dock = System.Windows.Forms.DockStyle.Fill
            Me.txtTotal.Location = New System.Drawing.Point(110, 171)
            Me.txtTotal.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.txtTotal.Name = "txtTotal"
            Me.txtTotal.ReadOnly = True
            Me.txtTotal.Size = New System.Drawing.Size(403, 23)
            Me.txtTotal.TabIndex = 11
            Me.txtTotal.TabStop = False
            Me.txtTotal.Text = "0.00"
            Me.txtTotal.TextAlign = System.Windows.Forms.HorizontalAlignment.Right
            '
            'lblNotes
            '
            Me.lblNotes.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left), System.Windows.Forms.AnchorStyles)
            Me.lblNotes.AutoSize = True
            Me.lblNotes.Location = New System.Drawing.Point(15, 204)
            Me.lblNotes.Margin = New System.Windows.Forms.Padding(3, 6, 8, 6)
            Me.lblNotes.Name = "lblNotes"
            Me.lblNotes.Size = New System.Drawing.Size(41, 15)
            Me.lblNotes.TabIndex = 12
            Me.lblNotes.Text = "&Notes:"
            '
            'txtNotes
            '
            Me.txtNotes.AcceptsReturn = True
            Me.txtNotes.Dock = System.Windows.Forms.DockStyle.Fill
            Me.txtNotes.Location = New System.Drawing.Point(110, 202)
            Me.txtNotes.Margin = New System.Windows.Forms.Padding(3, 4, 3, 4)
            Me.txtNotes.MaxLength = 1000
            Me.txtNotes.Multiline = True
            Me.txtNotes.Name = "txtNotes"
            Me.txtNotes.ScrollBars = System.Windows.Forms.ScrollBars.Vertical
            Me.txtNotes.Size = New System.Drawing.Size(403, 96)
            Me.txtNotes.TabIndex = 13
            '
            'lblStatus
            '
            Me.lblStatus.Anchor = System.Windows.Forms.AnchorStyles.Left
            Me.lblStatus.AutoSize = True
            Me.lblStatus.Location = New System.Drawing.Point(15, 315)
            Me.lblStatus.Margin = New System.Windows.Forms.Padding(3, 6, 8, 6)
            Me.lblStatus.Name = "lblStatus"
            Me.lblStatus.Size = New System.Drawing.Size(39, 15)
            Me.lblStatus.TabIndex = 14
            Me.lblStatus.Text = "Ready"
            '
            'flpActions
            '
            Me.flpActions.AutoSize = True
            Me.flpActions.AutoSizeMode = System.Windows.Forms.AutoSizeMode.GrowAndShrink
            Me.flpActions.Controls.Add(Me.btnCancel)
            Me.flpActions.Controls.Add(Me.btnSave)
            Me.flpActions.Dock = System.Windows.Forms.DockStyle.Right
            Me.flpActions.FlowDirection = System.Windows.Forms.FlowDirection.RightToLeft
            Me.flpActions.Location = New System.Drawing.Point(344, 305)
            Me.flpActions.Margin = New System.Windows.Forms.Padding(3, 6, 0, 0)
            Me.flpActions.Name = "flpActions"
            Me.flpActions.Size = New System.Drawing.Size(172, 36)
            Me.flpActions.TabIndex = 15
            Me.flpActions.WrapContents = False
            '
            'btnSave
            '
            Me.btnSave.AutoSize = True
            Me.btnSave.Location = New System.Drawing.Point(3, 3)
            Me.btnSave.MinimumSize = New System.Drawing.Size(80, 28)
            Me.btnSave.Name = "btnSave"
            Me.btnSave.Size = New System.Drawing.Size(80, 28)
            Me.btnSave.TabIndex = 0
            Me.btnSave.Text = "&Save"
            Me.btnSave.UseVisualStyleBackColor = True
            '
            'btnCancel
            '
            Me.btnCancel.AutoSize = True
            Me.btnCancel.CausesValidation = False
            Me.btnCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel
            Me.btnCancel.Location = New System.Drawing.Point(89, 3)
            Me.btnCancel.MinimumSize = New System.Drawing.Size(80, 28)
            Me.btnCancel.Name = "btnCancel"
            Me.btnCancel.Size = New System.Drawing.Size(80, 28)
            Me.btnCancel.TabIndex = 1
            Me.btnCancel.Text = "C&ancel"
            Me.btnCancel.UseVisualStyleBackColor = True
            '
            'errProvider
            '
            Me.errProvider.BlinkStyle = System.Windows.Forms.ErrorBlinkStyle.NeverBlink
            Me.errProvider.ContainerControl = Me
            '
            'FrmInvoice
            '
            Me.AcceptButton = Me.btnSave
            Me.AutoScaleDimensions = New System.Drawing.SizeF(96.0!, 96.0!)
            Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi
            Me.AutoValidate = System.Windows.Forms.AutoValidate.EnableAllowFocusChange
            Me.CancelButton = Me.btnCancel
            Me.ClientSize = New System.Drawing.Size(540, 360)
            Me.Controls.Add(Me.tlpRoot)
            Me.MinimumSize = New System.Drawing.Size(460, 340)
            Me.Name = "FrmInvoice"
            Me.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent
            Me.Text = "Invoice Entry"
            Me.tlpRoot.ResumeLayout(False)
            Me.tlpRoot.PerformLayout()
            CType(Me.numSubtotal, System.ComponentModel.ISupportInitialize).EndInit()
            CType(Me.numTaxRate, System.ComponentModel.ISupportInitialize).EndInit()
            Me.flpActions.ResumeLayout(False)
            Me.flpActions.PerformLayout()
            CType(Me.errProvider, System.ComponentModel.ISupportInitialize).EndInit()
            Me.ResumeLayout(False)
        End Sub

        Friend WithEvents tlpRoot As System.Windows.Forms.TableLayoutPanel
        Friend WithEvents lblInvoiceNumber As System.Windows.Forms.Label
        Friend WithEvents txtInvoiceNumber As System.Windows.Forms.TextBox
        Friend WithEvents lblCustomer As System.Windows.Forms.Label
        Friend WithEvents cboCustomer As System.Windows.Forms.ComboBox
        Friend WithEvents lblInvoiceDate As System.Windows.Forms.Label
        Friend WithEvents dtpInvoiceDate As System.Windows.Forms.DateTimePicker
        Friend WithEvents lblSubtotal As System.Windows.Forms.Label
        Friend WithEvents numSubtotal As System.Windows.Forms.NumericUpDown
        Friend WithEvents lblTaxRate As System.Windows.Forms.Label
        Friend WithEvents numTaxRate As System.Windows.Forms.NumericUpDown
        Friend WithEvents lblTotal As System.Windows.Forms.Label
        Friend WithEvents txtTotal As System.Windows.Forms.TextBox
        Friend WithEvents lblNotes As System.Windows.Forms.Label
        Friend WithEvents txtNotes As System.Windows.Forms.TextBox
        Friend WithEvents lblStatus As System.Windows.Forms.Label
        Friend WithEvents flpActions As System.Windows.Forms.FlowLayoutPanel
        Friend WithEvents btnSave As System.Windows.Forms.Button
        Friend WithEvents btnCancel As System.Windows.Forms.Button
        Friend WithEvents errProvider As System.Windows.Forms.ErrorProvider

    End Class

End Namespace
