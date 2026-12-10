# Distilled Root-Cause Diagnostic Rules (`debugger-diagnostics-agent`)

> Loaded automatically with `SKILL.md`. Keep strictly concise (`<= 120` lines hard cap; initialized `< 60` lines).

## Async, Threading & SynchronizationContext
- Never fix `.Result` / `.Wait()` WinForms or legacy ASP.NET deadlocks by wrapping UI code in `Task.Run`; propagate `async Task` (`Async Function ... As Task` in VB.NET) to the top-level event boundary so `WindowsFormsSynchronizationContext` stays unblocked without cross-thread UI faults.
- Never place `ConfigureAwait(false)` inside WinForms `Form`/`UserControl`, WPF ViewModels mutating bound UI collections, or Blazor components, because the continuation resumes on a ThreadPool worker and crashes on control access.
- Guard all post-`await` WinForms control updates with `if (IsDisposed || Disposing) return;` (`If Me.IsDisposed OrElse Me.Disposing Then Return`) and cancel a form-scoped `CancellationTokenSource` in `OnFormClosing`.
- Place `await semaphore.WaitAsync(ct)` immediately *before* `try { ... } finally { semaphore.Release(); }`, never inside `try`, so cancelled waits never corrupt semaphore counts.
- Never share a single scoped EF Core `DbContext` across `Task.WhenAll` branches or concurrent Blazor Server child components; `await` sequentially or inject `IDbContextFactory<TContext>`.

## Memory & WinForms GDI+ / USER Handle Exhaustion
- Calling `panel.Controls.Clear()` or `Controls.Remove(child)` detaches child controls without destroying native Win32 `HWND` or GDI handles; always iterate backwards, `RemoveAt(i)`, and call `child.Dispose()`.
- Modal WinForms dialogs opened with `ShowDialog()` are NOT auto-disposed on close; always wrap `ShowDialog()` instances in `using` / `Using ... End Using`.
- Never call `.Dispose()` on shared `System.Drawing.Brushes.*`, `Pens.*`, or `SystemFonts.*` singletons; only dispose custom `new SolidBrush/Pen/Font/Bitmap/Region` allocations.
- In VB.NET Forms subscribing to long-lived singletons via `WithEvents`, set the `WithEvents` field to `Nothing` during `Dispose` so compiler-generated `RemoveHandler` calls release the Form from GC roots.

## Runtime Binding, IIS & VB.NET Casts
- On 64-bit Windows, `<PlatformTarget>AnyCPU</PlatformTarget>` with `<Prefer32Bit>false</Prefer32Bit>` runs 64-bit and crashes (`BadImageFormatException` or `0x80040154`) when loading 32-bit COM/ActiveX/native DLLs; lock 32-bit COM hosts explicitly to `<PlatformTarget>x86</PlatformTarget>`.
- In `.NET Framework`, `<bindingRedirect>` entries only take effect inside the entry-point `.exe.config` or `Web.config`, and `newVersion` must match the DLL's metadata `AssemblyVersion`, not its NuGet package version.
- In VB.NET ADO.NET code, `row("Col") IsNot Nothing` is `True` for SQL `NULL` because `DBNull.Value` is an object instance; always check `row.IsNull("Col")` or `Convert.IsDBNull(val)` before `CDec`/`CInt`/`CStr`, and replace eager `IIf(...)` with short-circuiting `If(...)`.
