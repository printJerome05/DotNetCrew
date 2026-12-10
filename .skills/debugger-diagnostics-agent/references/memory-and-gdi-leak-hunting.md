# Memory Leak & WinForms GDI+ / USER Handle Exhaustion Hunting

## Table of Contents
1. [WinForms 10,000 GDI & USER Handle Crash Anatomy](#1-winforms-10000-gdi--user-handle-crash-anatomy)
2. [Hidden WinForms Handle Leaks (`Controls.Remove`, Icons, Regions, Bitmaps)](#2-hidden-winforms-handle-leaks-controlsremove-icons-regions-bitmaps)
3. [Managed Memory Root Leaks: C# `+=` and VB.NET `WithEvents` / `AddHandler`](#3-managed-memory-root-leaks-c--and-vbnet-withevents--addhandler)
4. [Timers, Static Caches, Closures & Large Object Heap (LOH) Fragmentation](#4-timers-static-caches-closures--large-object-heap-loh-fragmentation)
5. [CLI Diagnostic Playbook (`dotnet-counters`, `dotnet-gcdump`, `dotnet-dump`)](#5-cli-diagnostic-playbook-dotnet-counters-dotnet-gcdump-dotnet-dump)

---

## 1. WinForms 10,000 GDI & USER Handle Crash Anatomy

### Signature Crash Exceptions
- `System.ComponentModel.Win32Exception (0x80004005): Error creating window handle.`
- `System.Runtime.InteropServices.ExternalException (0x80004005): A generic error occurred in GDI+.`
- `System.ArgumentException: Parameter is not valid.` (thrown unpredictably inside `new Bitmap(...)`, `Graphics.FromImage(...)`, or `OnPaint` when GDI quota hits 10,000!)

### Why `.NET` Garbage Collection Does Not Save You in Time
Windows imposes a **hard per-process default cap of 10,000 GDI handles and 10,000 USER handles** (`HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Windows\GDIProcessHandleQuota`).

A `System.Drawing.Pen`, `SolidBrush`, `Font`, or `Region` occupies tiny managed memory (~32-64 bytes in Generation 0), so the CLR Garbage Collector feels **zero memory pressure** to run a full GC + Finalizer pass. Even if 9,950 `Font` wrappers sit unreferenced in Gen 1/Gen 2, the process hits 10,000 native Win32 GDI handles and **crashes immediately** before Finalizers ever run!

###Programmatic Handle Telemetry (P/Invoke `GetGuiResources`)
Use this snippet in a diagnostic timer or `./scratch/` repro to prove whether **GDI** (`uiFlags = 0`) or **USER** (`uiFlags = 1`) handles climb monotonically across screen refreshes:

```csharp
using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class GuiHandleProbe
{
    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(IntPtr hProcess, uint uiFlags);

    public static (uint GdiHandles, uint UserHandles) Snapshot()
    {
        IntPtr proc = Process.GetCurrentProcess().Handle;
        return (GetGuiResources(proc, 0), GetGuiResources(proc, 1));
    }
}
```
- **Climbing GDI handles (`uiFlags = 0`):** Leaking `Font`, `Pen`, `SolidBrush`, `LinearGradientBrush`, `Bitmap`, `Graphics`, `Region`, or `Icon.ToBitmap()`.
- **Climbing USER handles (`uiFlags = 1`):** Leaking `Control` / `UserControl` / `Form` (`HWND`), `ContextMenuStrip`, `Timer` (WinForms message window), or `Cursor`/`Icon` (`DestroyIcon` missing on `Icon.FromHandle(bmp.GetHicon())`).

---

## 2. Hidden WinForms Handle Leaks (`Controls.Remove`, Icons, Regions, Bitmaps)

### Trap A: `panel.Controls.Remove(child)` or `Controls.Clear()` Does NOT Dispose Controls!
This is the **#1 cause of `Error creating window handle`** in dashboard/POS WinForms apps (both C# and VB.NET).
- Calling `pnlHost.Controls.Clear()` detaches child `UserControl`s from the visual parent **without** destroying their underlying Win32 `HWND`s or detaching them from container/event roots! Opening and switching views 150 times with 70 child controls each = `10,500` USER handles -> instant crash.

**Surgical Fix (C# & VB.NET):**
```csharp
// SAFE: Snapshot backwards, remove from collection, AND explicitly Dispose() every child control
for (int i = pnlHost.Controls.Count - 1; i >= 0; i--)
{
    Control child = pnlHost.Controls[i];
    pnlHost.Controls.RemoveAt(i);
    child.Dispose();
}
```
```vbnet
' VB.NET Safe Control Teardown
For i As Integer = pnlHost.Controls.Count - 1 To 0 Step -1
    Dim child As Control = pnlHost.Controls(i)
    pnlHost.Controls.RemoveAt(i)
    child.Dispose()
Next
```

### Trap B: Allocating `Font`, `Pen`, or `Brush` Inside `OnPaint` / `CellPainting`
`DataGridView.CellPainting` fires **hundreds of times per second** while scrolling.
- **Never** dispose stock system brushes/pens (`Brushes.Red`, `Pens.Black`, `SystemFonts.DefaultFont`)—disposing a shared `System.Drawing.Brushes.*` singleton throws `ArgumentException` across the entire app!
- **Always** wrap custom `new SolidBrush(...)`, `new Pen(...)`, `new Font(...)`, and `new StringFormat()` inside `using` / `Using ... End Using`, or cache custom fonts once at the `Form` level and dispose them inside `Dispose(bool disposing)`.

### Trap C: Replacing `PictureBox.Image` or `Form.Region` Without Disposing the Old Instance
```csharp
// LEAK: Previous Bitmap stays alive in native GDI memory on every camera frame / preview update
picPreview.Image = LoadNextBitmap();

// SAFE: Detach first, dispose old image, assign new image
Image? old = picPreview.Image;
picPreview.Image = LoadNextBitmap();
old?.Dispose();
```
Similarly, assigning `btnRounded.Region = new Region(graphicsPath)` inside `OnResize` leaks the previous `HRGN` unless the old `Region` is captured and disposed!

### Trap D: Modal `ShowDialog()` Forms Never Disposed
Unlike modeless `frm.Show()` (which automatically calls `Dispose()` when closed), **a form shown via `frm.ShowDialog()` is intentionally NOT disposed on close** so callers can still read `frm.DialogResult` and dialog properties! Always wrap modal dialogs in `using (var dlg = new FrmInvoiceLookup())` (`Using dlg As New FrmInvoiceLookup()`).

---

## 3. Managed Memory Root Leaks: C# `+=` and VB.NET `WithEvents` / `AddHandler`

### Direction of Reference Inversion
When `Publisher.SomethingHappened += Subscriber.OnSomethingHappened`, **the `Publisher` stores a strong reference to `Subscriber`** inside its multicast delegate invocation list—not the other way around!
- If `Publisher` is a singleton service, static `SystemEvents.UserPreferenceChanged`, `Application.Idle`, or main MDI shell `Form`, and `Subscriber` is a transient child `Form` or scoped Presenter, **`Subscriber` (and its entire `DataTable` / UI tree!) can never be garbage-collected** until `-=` / `RemoveHandler` runs.

### Subtle VB.NET `WithEvents` & `AddHandler` Traps
1. **`WithEvents` Field Holding a Long-Lived Shared/Singleton Service:**
   ```vbnet
   Public Class FrmLiveTicker
       ' Assigning _feed connects Handles methods on FrmLiveTicker INTO PriceFeedSingleton!
       Private WithEvents _feed As PriceFeedService = PriceFeedService.Instance

       Private Sub _feed_TickReceived(sender As Object, e As TickEventArgs) Handles _feed.TickReceived
           ' ...
       End Sub
   End Class
   ```
   When `FrmLiveTicker` closes, `PriceFeedService.Instance` still holds `FrmLiveTicker` alive forever **unless** `OnFormClosed` / `Dispose` explicitly sets `_feed = Nothing`! (In VB.NET, setting a `WithEvents` property to `Nothing` automatically executes compiler-generated `RemoveHandler` calls for every `Handles` clause!).
2. **Anonymous Lambda Subscriptions Cannot Be Unsubscribed Inline:**
   - `AddHandler _bus.OrderUpdated, Sub(s, e) RefreshGrid()` creates an anonymous closure delegate you have no reference to pass to `RemoveHandler`. Store the `EventHandler` in a private field or use a named method so `RemoveHandler _bus.OrderUpdated, AddressOf OnOrderUpdated` cleanly detaches on disposal.

---

## 4. Timers, Static Caches, Closures & Large Object Heap (LOH) Fragmentation

| Leak Vector | Root Retention Mechanism | Deterministic Fix |
| :--- | :--- | :--- |
| **`System.Timers.Timer` / `System.Threading.Timer`** | Active timers sit in the CLR's global `TimerQueue` (a GC root!), pinning their callback target and everything reachable from it even if the owning service variable went out of scope. | Stop and call `.Dispose()` (`IAsyncDisposable.DisposeAsync()` for `Threading.Timer` or replace with `PeriodicTimer` in a `using` loop on `.NET 6+`). |
| **Unbounded `ConcurrentDictionary` / `IMemoryCache` without Eviction** | Static/singleton dictionaries keyed by `Guid`, correlation ID, or dynamic SQL query string grow linearly until `OutOfMemoryException`. | Use `IMemoryCache` with `AbsoluteExpirationRelativeToNow` + `SizeLimit`, or `ConditionalWeakTable<TKey, TValue>` when tying metadata to object lifetimes. |
| **LINQ / Lambda Closure Over Large `byte[]` or `DataTable`** | Returning a small `Func<decimal>` closure from a method that also has a 25 MB `byte[] rawPdf` in the same lexical scope captures a shared compiler display class if both variables share scope. | Extract local helper functions (`static` local functions in C#) so closures capture *only* explicit primitive parameters. |
| **LOH Allocations (`>= 85,000` bytes)** | Repeatedly allocating large `byte[]` buffers (PDF exports, Excel `MemoryStream.ToArray()`, JSON payloads >85 KB) goes straight to the **Large Object Heap**, triggering expensive Gen 2 blocking GCs and virtual address fragmentation (especially fatal in 32-bit `x86` processes capped at ~1.5-2 GB!). | Use `ArrayPool<byte>.Shared.Rent(...)`, `Microsoft.IO.RecyclableMemoryStream`, or stream directly via `PipeWriter`/`Stream` without materializing `.ToArray()`. |

---

## 5. CLI Diagnostic Playbook (`dotnet-counters`, `dotnet-gcdump`, `dotnet-dump`)

### Step 1: Differentiate Managed Heap Leak vs. Unmanaged / Native Leak (`dotnet-counters`)
Monitor live metrics on a running `.NET` process (`<PID>`):
```powershell
dotnet-counters monitor -p <PID> --refresh-interval 2 System.Runtime
```
- **`gc-heap-size` climbs steadily after Gen 2 GCs (`gen-2-gc-count` incrementing):** **Managed root leak** (event handler, static collection, pinned buffer, undisposed `DbContext` change tracker).
- **`working-set` climbs steadily while `gc-heap-size` stays flat:** **Unmanaged / native leak** (GDI+ `Bitmap`/`Font`, COM `Marshal.ReleaseComObject` missing on Excel/Word interop, P/Invoke `AllocHGlobal`, SQLite/native library handles).

### Step 2: Capture Two Diffable Heap Snapshots (`dotnet-gcdump`)
Never analyze a single heap snapshot in isolation—baseline startup allocations obscure slow leaks.
1. Warm up the workflow once, trigger GC if diagnostic endpoint exists, and capture Baseline A:
   `dotnet-gcdump collect -p <PID> -o ./scratch/baseline.gcdump`
2. Execute the suspected leaky action **50 times** (e.g., open/close `FrmOrderDetails` 50x or replay 500 API requests) and capture Snapshot B:
   `dotnet-gcdump collect -p <PID> -o ./scratch/after50x.gcdump`
3. Look for exact **50x instance multipliers** (`FrmOrderDetails` count == 50, `BindingSource` count == 50) and inspect the **Paths to GC Root** (`static` field, `EventHandler`, `TimerQueueHolder`, `ConditionalWeakTable`).

### Step 3: Deep Crash / Deadlock Dump Inspection (`dotnet-dump` SOS Commands)
When investigating a hung process or production crash `.dmp`:
```text
dotnet-dump analyze ./scratch/hang.dmp
> clrthreads                  # List all managed threads & check Lock Count
> parallelstacks              # Group blocked threads sharing identical .Result / Wait call stacks
> syncblk                     # Show exact C# lock / VB SyncLock Monitor owners and waiters!
> dumpheap -stat              # Histogram of managed object counts and total bytes by type
> dumpheap -mt <MethodTable>  # Find addresses of leaked instances
> gcroot <ObjectAddress>      # Print exact reference chain pinning the leaked object in memory!
> pe                          # Print Exception (and inner exception) on current crashing thread
```
