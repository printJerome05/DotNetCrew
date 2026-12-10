# Proven Patterns — `winforms-desktop-agent`

Battle-tested WinForms & WPF code recipes discovered across C# and VB.NET projects.

## 1. Safe Async Button Handler with Form-Lifetime Cancellation (C# & VB.NET)
```csharp
private readonly CancellationTokenSource _formCts = new();

private async void btnSave_Click(object? sender, EventArgs e)
{
    btnSave.Enabled = false;
    try
    {
        await _presenter.SaveAsync(_formCts.Token);
    }
    catch (OperationCanceledException) { /* Form closed or user cancelled */ }
    catch (Exception ex)
    {
        if (!IsDisposed) MessageBox.Show(this, ex.Message, "Save Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
    finally
    {
        if (!IsDisposed) btnSave.Enabled = true;
    }
}
```
```vbnet
Private ReadOnly _formCts As New CancellationTokenSource()

Private Async Sub btnSave_Click(sender As Object, e As EventArgs) Handles btnSave.Click
    btnSave.Enabled = False
    Try
        Await _presenter.SaveAsync(_formCts.Token)
    Catch ex As OperationCanceledException
        ' Form closed or cancelled
    Catch ex As Exception
        If Not IsDisposed Then
            MessageBox.Show(Me, ex.Message, "Save Failed", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End If
    Finally
        If Not IsDisposed Then btnSave.Enabled = True
    End Try
End Sub
```

## 2. Double-Buffered `DataGridView` Helper
Enable `DoubleBuffered` via a tiny derived `BufferedDataGridView` control (avoid reflection hacks in AOT/strict environments) and wrap bulk `BindingSource` reloads in `SuspendLayout()` / `RaiseListChangedEvents = False` ... `ResetBindings(False)` / `ResumeLayout()`.
