<#
.SYNOPSIS
    Self-test harness for Pod 04 (winforms-desktop-agent) verifying Test-WinFormsDesignerSafety.ps1 across valid and broken C#/VB.NET Designer & Form fixtures.
#>
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$podRoot = Split-Path -Parent $PSScriptRoot
$scannerScript = Join-Path $podRoot 'scripts\Test-WinFormsDesignerSafety.ps1'

if (-not (Test-Path -LiteralPath $scannerScript)) {
    Write-Error "Scanner script not found at: $scannerScript"
    exit 1
}

$tempDir = Join-Path $PSScriptRoot ("_tmp_selftest_" + [Guid]::NewGuid().ToString('N'))
$badDir = Join-Path $tempDir 'bad'
$goodDir = Join-Path $tempDir 'good'
New-Item -ItemType Directory -Path $badDir -Force | Out-Null
New-Item -ItemType Directory -Path $goodDir -Force | Out-Null

try {
    # 1. Broken VB.NET Form + Designer pair + Orphaned C# Form without Designer
    $badVbForm = @'
Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.Drawing
Imports System.Windows.Forms

Public Partial Class FrmBrokenInvoice
    Inherits Form

    Public Sub New()
        InitializeComponent()
    End Sub

    Private Sub btnLoad_Click(sender As Object, e As EventArgs) Handles btnLoad.Click
        Dim data = LoadInvoiceAsync().Result
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        MyBase.OnPaint(e)
        Dim headerFont As New Font("Segoe UI", 12.0F)
        e.Graphics.DrawString("Invoice", headerFont, Brushes.Black, 10.0F, 10.0F)
    End Sub
End Class
'@

    $badVbDesigner = @'
<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class FrmBrokenInvoice
    Inherits System.Windows.Forms.Form

    Private components As System.ComponentModel.IContainer
    Friend WithEvents btnLoad As System.Windows.Forms.Button

    Private Sub InitializeComponent()
        Me.btnLoad = New System.Windows.Forms.Button()
        Me.SuspendLayout()
        If Environment.MachineName = "PROD" Then
            Me.btnLoad.Text = "Load Prod"
        End If
        Dim cmd As New System.Data.SqlClient.SqlCommand("SELECT 1")
        Me.Controls.Add(Me.btnLoad)
        Me.ResumeLayout(False)
    End Sub
End Class
'@

    $orphanCsForm = @'
using System;
using System.Drawing;
using System.Windows.Forms;

public partial class FrmMissingDesigner : Form
{
    public FrmMissingDesigner()
    {
        InitializeComponent();
    }

    private void btnExport_Click(object sender, EventArgs e)
    {
        var bmp = new Bitmap(200, 100);
        ExportAsync().Wait();
    }
}
'@

    [System.IO.File]::WriteAllText((Join-Path $badDir 'FrmBrokenInvoice.vb'), $badVbForm)
    [System.IO.File]::WriteAllText((Join-Path $badDir 'FrmBrokenInvoice.Designer.vb'), $badVbDesigner)
    [System.IO.File]::WriteAllText((Join-Path $badDir 'FrmMissingDesigner.cs'), $orphanCsForm)

    # 2. Clean C# and VB.NET Form + Designer pairs
    $goodCsForm = @'
using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

public partial class FrmCleanOrder : Form
{
    private readonly CancellationTokenSource _cts = new CancellationTokenSource();

    public FrmCleanOrder()
    {
        InitializeComponent();
    }

    private async void btnSave_Click(object sender, EventArgs e)
    {
        try
        {
            await Task.Delay(10, _cts.Token);
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var accentBrush = new SolidBrush(Color.FromArgb(30, 64, 175));
        e.Graphics.FillRectangle(accentBrush, 0, 0, 20, 20);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _cts.Cancel();
        base.OnFormClosing(e);
    }
}
'@

    $goodCsDesigner = @'
partial class FrmCleanOrder
{
    private System.ComponentModel.IContainer components = null;
    private System.Windows.Forms.Button btnSave;
    private System.Windows.Forms.Label lblTitle;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        this.btnSave = new System.Windows.Forms.Button();
        this.lblTitle = new System.Windows.Forms.Label();
        this.SuspendLayout();
        this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblTitle.Location = new System.Drawing.Point(12, 12);
        this.lblTitle.Name = "lblTitle";
        this.lblTitle.Size = new System.Drawing.Size(120, 20);
        this.lblTitle.TabIndex = 0;
        this.lblTitle.Text = "Clean Order";
        this.btnSave.Location = new System.Drawing.Point(12, 42);
        this.btnSave.Name = "btnSave";
        this.btnSave.Size = new System.Drawing.Size(90, 28);
        this.btnSave.TabIndex = 1;
        this.btnSave.Text = "&Save";
        this.btnSave.Click += new System.EventHandler(this.btnSave_Click);
        this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        this.ClientSize = new System.Drawing.Size(320, 120);
        this.Controls.Add(this.lblTitle);
        this.Controls.Add(this.btnSave);
        this.Name = "FrmCleanOrder";
        this.Text = "Order";
        this.ResumeLayout(false);
    }
}
'@

    $goodVbForm = @'
Option Strict On
Option Explicit On
Option Infer On

Imports System
Imports System.Drawing
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

Public Partial Class FrmCleanLedger
    Inherits Form

    Public Sub New()
        InitializeComponent()
    End Sub

    Private Async Sub btnRefresh_Click(sender As Object, e As EventArgs) Handles btnRefresh.Click
        Await Task.Delay(10)
    End Sub

    Protected Overrides Sub OnPaint(e As PaintEventArgs)
        MyBase.OnPaint(e)
        Using borderPen As New Pen(Color.DarkSlateGray, 1.0F)
            e.Graphics.DrawRectangle(borderPen, 0, 0, 50, 50)
        End Using
    End Sub
End Class
'@

    $goodVbDesigner = @'
<Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
Partial Class FrmCleanLedger
    Inherits System.Windows.Forms.Form

    Private components As System.ComponentModel.IContainer
    Friend WithEvents btnRefresh As System.Windows.Forms.Button

    <System.Diagnostics.DebuggerNonUserCode()>
    Protected Overrides Sub Dispose(ByVal disposing As Boolean)
        If disposing AndAlso components IsNot Nothing Then
            components.Dispose()
        End If
        MyBase.Dispose(disposing)
    End Sub

    Private Sub InitializeComponent()
        Me.btnRefresh = New System.Windows.Forms.Button()
        Me.SuspendLayout()
        Me.btnRefresh.Location = New System.Drawing.Point(16, 16)
        Me.btnRefresh.Name = "btnRefresh"
        Me.btnRefresh.Size = New System.Drawing.Size(96, 28)
        Me.btnRefresh.TabIndex = 0
        Me.btnRefresh.Text = "&Refresh"
        Me.AutoScaleDimensions = New System.Drawing.SizeF(7.0F, 15.0F)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
        Me.ClientSize = New System.Drawing.Size(300, 120)
        Me.Controls.Add(Me.btnRefresh)
        Me.Name = "FrmCleanLedger"
        Me.Text = "Ledger"
        Me.ResumeLayout(False)
    End Sub
End Class
'@

    [System.IO.File]::WriteAllText((Join-Path $goodDir 'FrmCleanOrder.cs'), $goodCsForm)
    [System.IO.File]::WriteAllText((Join-Path $goodDir 'FrmCleanOrder.Designer.cs'), $goodCsDesigner)
    [System.IO.File]::WriteAllText((Join-Path $goodDir 'FrmCleanLedger.vb'), $goodVbForm)
    [System.IO.File]::WriteAllText((Join-Path $goodDir 'FrmCleanLedger.Designer.vb'), $goodVbDesigner)

    # Assert bad directory catches all 4 desktop safety rules
    $badReport = (& $scannerScript -Path $badDir | Out-String) | ConvertFrom-Json
    $badRules = @($badReport.issues | ForEach-Object { $_.rule })

    foreach ($expectedRule in @(
        'ForbiddenLogicInInitializeComponent',
        'MissingFormDesignerPair',
        'UiThreadSyncOverAsync',
        'UndisposedGdiObject'
    )) {
        if ($badRules -notcontains $expectedRule) {
            throw "Expected rule '$expectedRule' was NOT detected in broken WinForms fixtures. Detected: $($badRules -join ', ')"
        }
    }

    # Assert good directory passes with 0 issues (including valid Font assignment inside InitializeComponent!)
    $goodReport = (& $scannerScript -Path $goodDir | Out-String) | ConvertFrom-Json
    if (-not $goodReport.passed -or $goodReport.issueCount -ne 0) {
        throw "Expected clean WinForms fixtures to pass with 0 issues, but got $($goodReport.issueCount): $($goodReport.issues | ConvertTo-Json -Compress)"
    }

    Write-Output ([PSCustomObject]@{
        pod           = 'winforms-desktop-agent'
        status        = 'PASSED'
        badDetections = $badReport.issueCount
        goodIssues    = $goodReport.issueCount
    } | ConvertTo-Json -Depth 4)
    exit 0
}
finally {
    if (Test-Path -LiteralPath $tempDir) {
        Remove-Item -LiteralPath $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
