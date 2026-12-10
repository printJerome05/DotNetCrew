# Proven Diagnostic & Remediation Patterns (`debugger-diagnostics-agent`)

Battle-tested forensic probes and safe remediation snippets curated across C# and VB.NET debugging investigations.

---

## Pattern 1: Safe WinForms Dynamic Host Panel Swap (C# & VB.NET)
Prevents `Win32Exception: Error creating window handle` (10,000 USER/GDI handle exhaustion) when swapping `UserControl` views inside MDI/dashboard shells.

```csharp
public static void ReplaceHostedView(Panel hostPanel, UserControl nextView)
{
    hostPanel.SuspendLayout();
    try
    {
        for (int i = hostPanel.Controls.Count - 1; i >= 0; i--)
        {
            Control existing = hostPanel.Controls[i];
            hostPanel.Controls.RemoveAt(i);
            existing.Dispose();
        }
        nextView.Dock = DockStyle.Fill;
        hostPanel.Controls.Add(nextView);
    }
    finally
    {
        hostPanel.ResumeLayout(performLayout: true);
    }
}
```

---

## Pattern 2: VB.NET Cancellation-Safe Async Form Lifecycle
Prevents both `WindowsFormsSynchronizationContext` `.Result` deadlocks and post-close `ObjectDisposedException` crashes when users close a Form while a slow SQL/HTTP call is in flight.

```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports System.Threading

Public Partial Class FrmCustomerLedger
    Private ReadOnly _lifetimeCts As New CancellationTokenSource()

    Protected Overrides Sub OnFormClosing(e As FormClosingEventArgs)
        _lifetimeCts.Cancel()
        MyBase.OnFormClosing(e)
    End Sub

    Private Async Sub btnRefresh_Click(sender As Object, e As EventArgs) Handles btnRefresh.Click
        btnRefresh.Enabled = False
        Try
            Dim rows = Await _ledgerRepo.GetEntriesAsync(_customerId, _lifetimeCts.Token)
            If Me.IsDisposed OrElse Me.Disposing Then Return
            bsLedger.DataSource = rows
        Catch ex As OperationCanceledException When _lifetimeCts.IsCancellationRequested
            ' Expected clean cancellation on form close
        Catch ex As Exception
            If Not Me.IsDisposed Then
                MessageBox.Show(Me, ex.Message, "Ledger Refresh Failed", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End If
        Finally
            If Not Me.IsDisposed Then btnRefresh.Enabled = True
            ' Note: _lifetimeCts is disposed in Form.Dispose(disposing)
        End Try
    End Sub
End Class
```

---

## Pattern 3: Unwrapping Composite Startup / Reflection Exceptions for Logs
Reveals hidden `LoaderExceptions` and inner `SqlException` details during IIS `500.30` or plugin startup failures.

```csharp
public static string FormatDeepException(Exception ex)
{
    var sb = new System.Text.StringBuilder();
    void Walk(Exception? current, int depth)
    {
        if (current is null) return;
        sb.AppendLine($"[Depth {depth}] {current.GetType().FullName}: {current.Message}");
        if (current is System.Reflection.ReflectionTypeLoadException rtle)
        {
            foreach (Exception? le in rtle.LoaderExceptions)
                sb.AppendLine($"  -> LoaderException: {le?.GetType().Name}: {le?.Message}");
        }
        if (current is AggregateException agg)
        {
            foreach (Exception inner in agg.Flatten().InnerExceptions)
                Walk(inner, depth + 1);
            return;
        }
        Walk(current.InnerException, depth + 1);
    }
    Walk(ex, 0);
    return sb.ToString();
}
```
