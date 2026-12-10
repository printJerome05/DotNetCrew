# PerMonitorV2 High-DPI, UI Threading & GDI+ Resource Discipline

## Table of Contents
1. [PerMonitorV2 High-DPI Configuration (`.NET 8+` vs `.NET Framework 4.x`)](#1-permonitorv2-high-dpi-configuration-net-8-vs-net-framework-4x)
2. [Container-First Responsive WinForms Layouts](#2-container-first-responsive-winforms-layouts)
3. [Preventing `WindowsFormsSynchronizationContext` Deadlocks](#3-preventing-windowsformssynchronizationcontext-deadlocks)
4. [Safe Cross-Thread Marshaling & `FormClosing` Cancellation](#4-safe-cross-thread-marshaling--formclosing-cancellation)
5. [Deterministic GDI+ Disposal & Preventing the 10,000 Handle Crash](#5-deterministic-gdi-disposal--preventing-the-10000-handle-crash)

---

## 1. PerMonitorV2 High-DPI Configuration (`.NET 8+` vs `.NET Framework 4.x`)

Users routinely drag enterprise desktop windows between a 150%/200% laptop screen and a 100% 1080p dock monitor. Without `PerMonitorV2`, Windows bitmap-stretches the window (blurry text) or clips controls.

### Modern `.NET 8/9/10-windows`
- Ensure `<ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>` is set in `.csproj`/`.vbproj` (default via `ApplicationConfiguration.Initialize()` in C# `Program.cs` or VB Application Framework properties).
- Never call `Application.SetHighDpiMode(...)` *after* creating the first `Form` or calling `MessageBox.Show`—DPI awareness is locked once the first top-level HWND is created.

### Legacy `.NET Framework 4.7.2` / `4.8`
Enable `PerMonitorV2` on Windows 10 Creators Update (1703+) by configuring **both** `app.manifest` (removing legacy `<dpiAware>` conflict or specifying `<dpiAwareness>PerMonitorV2</dpiAwareness>`) and `App.config`:

```xml
<configuration>
  <System.Windows.Forms.ApplicationConfigurationSection>
    <add key="DpiAwareness" value="PerMonitorV2" />
    <add key="EnableWindowsFormsHighDpiAutoResizing" value="true" />
  </System.Windows.Forms.ApplicationConfigurationSection>
</configuration>
```

---

## 2. Container-First Responsive WinForms Layouts

Absolute pixel positioning (`Location = new Point(412, 288)`) breaks whenever font size, localization text length, or monitor DPI changes.

1. **Build Layout Skeletons with `TableLayoutPanel` & `FlowLayoutPanel`:**
   - **Form Shell:** 3-row `TableLayoutPanel` (`Dock = Fill`):
     - Row 0 (`AutoSize`): Filter / header toolbar
     - Row 1 (`Percent 100%`): Primary `DataGridView` or `TabControl` (`Dock = Fill`)
     - Row 2 (`AutoSize`): Status label + right-aligned `FlowLayoutPanel` (`FlowDirection = RightToLeft`, `AutoSize = true`) for `Cancel` and `Save` buttons!
   - **Data-Entry Field Grid:** Label column = `AutoSize` (`Anchor = Left` vertically centered), Input column = `Percent 100%` (`Dock = Fill` or `Anchor = Left | Right`).
2. **Scale Custom Pixel Metrics via `DeviceDpi`:**
   - Whenever custom code calculates row heights, icon sizes, or splitter distances at runtime, convert logical 96-DPI pixels via `LogicalToDeviceUnits(28)` (`Me.LogicalToDeviceUnits(28)`) instead of hardcoding `28`!
   - Handle `OnDpiChanged(DpiChangedEventArgs e)` on custom owner-drawn controls to swap image lists or recalculate cached layout metrics when dragged to another monitor.

---

## 3. Preventing `WindowsFormsSynchronizationContext` Deadlocks

### Anatomy of the Classic WinForms Freeze
```csharp
// FATAL DEADLOCK — DO NOT WRITE THIS:
private void btnLoad_Click(object sender, EventArgs e)
{
    var invoices = GetInvoicesAsync().Result; // Blocks UI thread!
    dgvInvoices.DataSource = invoices;
}

private async Task<List<InvoiceDto>> GetInvoicesAsync()
{
    var json = await _httpClient.GetStringAsync(url); // Captures WindowsFormsSynchronizationContext!
    // When HTTP finishes, continuation posts via Send/Post to the UI message pump...
    // ...which is permanently blocked on .Result above! Instant 100% hang!
    return JsonSerializer.Deserialize<List<InvoiceDto>>(json)!;
}
```

### The Fix (C# & VB.NET)
1. **Make the top-level event handler `async void` (`Async Sub` in VB.NET)** and `await` (`Await`) all the way down—keep the UI message pump alive while showing a busy state and disabling duplicate clicks!
2. **In shared non-UI library/service methods:** Use `.ConfigureAwait(false)` so library continuations do not needlessly queue onto the UI thread.
3. **In Form / Presenter UI methods:** Keep default `await` (`ConfigureAwait(true)`) so lines immediately after `await` execute safely on the UI thread with full access to controls!

---

## 4. Safe Cross-Thread Marshaling & `FormClosing` Cancellation

### Lifetime-Bound `CancellationTokenSource` + Re-Entrancy Guard (C# & VB.NET)

**C#:**
```csharp
private CancellationTokenSource _formCts = new();
private bool _isSaving;

private async void btnSave_Click(object? sender, EventArgs e)
{
    if (_isSaving) return;
    _isSaving = true;
    btnSave.Enabled = false;
    UseWaitCursor = true;

    try
    {
        await _presenter.SaveAsync(_formCts.Token);
    }
    catch (OperationCanceledException) when (_formCts.IsCancellationRequested)
    {
        // Form is closing; exit silently
    }
    catch (Exception ex)
    {
        if (!IsDisposed && !Disposing)
        {
            MessageBox.Show(this, ex.Message, "Save Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
    finally
    {
        _isSaving = false;
        if (!IsDisposed && !Disposing)
        {
            UseWaitCursor = false;
            btnSave.Enabled = true;
        }
    }
}

protected override void OnFormClosing(FormClosingEventArgs e)
{
    _formCts.Cancel();
    base.OnFormClosing(e);
}

protected override void Dispose(bool disposing)
{
    if (disposing)
    {
        _formCts.Dispose();
        components?.Dispose();
    }
    base.Dispose(disposing);
}
```

### `BeginInvoke` vs `Invoke` Deadlock Trap
When a background thread (`FileSystemWatcher`, serial port `DataReceived`, SignalR client callback) pushes updates to a `Control`:
- **NEVER call synchronous `this.Invoke(...)` if the UI thread could enter `FormClosing`!** If the UI thread waits for the background worker to stop while the background worker blocks inside `this.Invoke(...)` waiting for the UI thread, the app freezes permanently on close.
- Always guard `IsHandleCreated && !IsDisposed && !Disposing` and call **`BeginInvoke`** (re-checking `IsDisposed` inside the marshaled lambda!):

```vbnet
Private Sub MarshalToUi(action As Action)
    If IsDisposed OrElse Disposing OrElse Not IsHandleCreated Then Return
    If InvokeRequired Then
        BeginInvoke(New Action(Sub()
                                   If Not IsDisposed AndAlso Not Disposing Then
                                       action()
                                   End If
                               End Sub))
    Else
        action()
    End If
End Sub
```

---

## 5. Deterministic GDI+ Disposal & Preventing the 10,000 Handle Crash

Windows enforces a hard per-process cap (default `10,000`) on GDI and USER handles (`GDIProcessHandleQuota`). Finalizers do not run fast enough when `OnPaint` or `CellPainting` fires 60 times per second!

1. **Always `using` / `Using` Transient Drawing Objects in `OnPaint` / `CellPainting`:**
   ```csharp
   protected override void OnPaint(PaintEventArgs e)
   {
       base.OnPaint(e);
       using var badgeBrush = new SolidBrush(Color.FromArgb(22, 163, 74));
       using var borderPen = new Pen(Color.FromArgb(21, 128, 61), LogicalToDeviceUnits(1));
       e.Graphics.FillRectangle(badgeBrush, ClientRectangle);
       e.Graphics.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
       // NEVER call e.Graphics.Dispose() — WinForms owns PaintEventArgs.Graphics!
   }
   ```
2. **Never Dispose Shared System Stock Objects:** Calling `.Dispose()` on `Brushes.Red`, `Pens.Black`, `SystemBrushes.Window`, or `SystemFonts.DefaultFont` throws `ArgumentException` and corrupts subsequent painting across the entire process!
3. **Swap `PictureBox.Image` Without Leaking Bitmaps:**
   ```csharp
   var previousImage = picPreview.Image;
   picPreview.Image = new Bitmap(stream); // Note: Bitmap keeps stream open unless cloned or stream kept alive!
   previousImage?.Dispose();
   ```
   *(Bitmap Stream Gotcha: GDI+ requires the backing `Stream` of `new Bitmap(stream)` to remain open for the lifetime of the `Bitmap`! When loading from disk without locking the file, read bytes into a `MemoryStream` or clone into a standalone pixel `new Bitmap(tempBitmap)` inside `using`.)*
4. **Dynamic Control Removal:** Removing a control via `panel.Controls.Remove(child)` or `panel.Controls.Clear()` **does NOT dispose the removed controls**—their HWNDs and GDI handles leak forever! Always iterate backwards and call `child.Dispose()` explicitly when clearing dynamic controls!
