# .NET Deadlock, SynchronizationContext & Async Lifecycle Debugging

## Table of Contents
1. [Classic Single-Thread SynchronizationContext Deadlocks (C# & VB.NET)](#1-classic-single-thread-synchronizationcontext-deadlocks-c--vbnet)
2. [`async void` (C#) and `Async Sub` (VB.NET) Unobserved Crash Mechanics](#2-async-void-c-and-async-sub-vbnet-unobserved-crash-mechanics)
3. [`ConfigureAwait(False)` Library vs. UI Layer Rules](#3-configureawaitfalse-library-vs-ui-layer-rules)
4. [`SemaphoreSlim` Non-Reentrancy & Lock-Ordering Deadlocks](#4-semaphoreslim-non-reentrancy--lock-ordering-deadlocks)
5. [EF Core Concurrent `DbContext` Access (`InvalidOperationException`)](#5-ef-core-concurrent-dbcontext-access-invalidoperationexception)
6. [`ObjectDisposedException` After Scope, HttpClient, or Form Closure](#6-objectdisposedexception-after-scope-httpclient-or-form-closure)

---

## 1. Classic Single-Thread SynchronizationContext Deadlocks (C# & VB.NET)

### Runtime Anatomy (Why It Freezes Instantly)
In **WinForms** (`WindowsFormsSynchronizationContext`), **WPF** (`DispatcherSynchronizationContext`), and **legacy ASP.NET `.NET Framework` (`System.Web.AspNetSynchronizationContext`)**, `await` / `Await` captures `SynchronizationContext.Current` before yielding. When the awaited I/O `Task` completes, its continuation is posted back to that **exact single thread** (or single-request context in `System.Web`).

If upstream code blocks that thread synchronously via `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`, or `Task.WaitAll()`:
1. **UI / Request Thread** calls `GetInvoiceTotalAsync().Result` and blocks waiting for the `Task` to transition to `RanToCompletion`.
2. Inside `GetInvoiceTotalAsync()`, `await httpClient.GetAsync(...)` completes on an I/O completion port and calls `SynchronizationContext.Post(...)` to run the remainder of `GetInvoiceTotalAsync()` on the UI / Request Thread.
3. **Mutual Wait:** The continuation cannot run until the UI / Request Thread returns to the message pump, and the UI / Request Thread refuses to return to the message pump until the continuation finishes. Both wait forever with **0% CPU**.

> **Contrast with Modern ASP.NET Core:** ASP.NET Core (`net8.0+`) removed `AspNetSynchronizationContext` (`SynchronizationContext.Current` is `null`). Calling `.Result` in ASP.NET Core usually does *not* deadlock on a single request, **unless** thread-pool starvation occurs under load (all ThreadPool worker threads blocked in `.Result` while queued continuations wait for a worker thread).

### Vulnerable VB.NET WinForms Pattern vs. Surgical Fix
```vbnet
' DEADLOCK: Blocks WindowsFormsSynchronizationContext while Await inside service posts back to UI thread
Private Sub btnSave_Click(sender As Object, e As EventArgs) Handles btnSave.Click
    Dim receiptId As Integer = _billingService.SubmitInvoiceAsync(_currentInvoice).Result
    lblStatus.Text = $"Saved #{receiptId}"
End Sub

' SURGICAL FIX: Async Sub ONLY at the top-level WinForms Handles boundary + re-entrancy guard
Private Async Sub btnSave_Click(sender As Object, e As EventArgs) Handles btnSave.Click
    btnSave.Enabled = False
    Try
        Dim receiptId As Integer = Await _billingService.SubmitInvoiceAsync(_currentInvoice, _cts.Token)
        If Not Me.IsDisposed Then
            lblStatus.Text = $"Saved #{receiptId}"
        End If
    Catch ex As OperationCanceledException
        ' Form closed or user cancelled cleanly
    Catch ex As Exception
        If Not Me.IsDisposed Then
            MessageBox.Show(Me, ex.Message, "Save Failed", MessageBoxButtons.OK, MessageBoxIcon.Error)
        End If
    Finally
        If Not Me.IsDisposed Then btnSave.Enabled = True
    End Try
End Sub
```

### Dangerous Anti-Fixes to Reject
- **Wrapping UI code in `Task.Run`:** Moving `SubmitInvoiceAsync` into `Task.Run(() => _billingService.SubmitInvoiceAsync(...)).Result` burns an extra thread and **breaks** if anything inside reads `DbContext` bound to the UI scope or touches a WinForms control (`InvalidOperationException: Cross-thread operation not valid`).
- **Calling `Application.DoEvents()` in a spin loop:** Causes catastrophic UI re-entrancy—users can click `btnSave` a second time or close the `Form` mid-save while local stack frames are still active!

---

## 2. `async void` (C#) and `Async Sub` (VB.NET) Unobserved Crash Mechanics

### Why Process-Terminating Crashes Bypass `try / catch`
A method returning `async void` (C#) or `Async Sub` (VB.NET) returns no `Task` object to its caller. When an exception escapes an `async void` / `Async Sub` method:
- Its state machine posts the exception directly onto `SynchronizationContext.Current` (or the `ThreadPool` unhandled exception pipeline if no context exists).
- A `try { FireAndForgetAsyncVoid(); } catch (Exception)` around the call site **never catches the exception** because the caller already exited before the `await` faulted!
- In Console apps, Worker Services, ASP.NET Core background tasks, and xUnit tests, an unhandled exception inside `async void` / `Async Sub` triggers `AppDomain.CurrentDomain.UnhandledException` and **terminates the entire `.exe` / `w3wp.exe` process**.

### Diagnostic Checklist
1. Scan C# for `async\s+void\s+` and VB.NET for `Async\s+Sub\s+`.
2. **Permitted boundary:** Top-level WinForms/WPF UI event handlers (`Handles btn.Click`, `Loaded += ...`) *must* wrap their entire body in `try / catch` (`Try ... Catch ... End Try`).
3. **Forbidden everywhere else:** Delegate lambdas passed to `List.ForEach(async x => ...)` or `Timer.Elapsed += async (s, e) => ...` compile silently as `async void`! Replace `ForEach(async ...)` with `foreach (var x in items) { await ... }` or `await Task.WhenAll(items.Select(x => ProcessAsync(x)))`.

---

## 3. `ConfigureAwait(False)` Library vs. UI Layer Rules

| Code Layer | Use `ConfigureAwait(false)`? | Why It Matters |
| :--- | :--- | :--- |
| **Shared Class Libraries, Data Repositories, HTTP Clients (`net472` / `netstandard2.0` / multi-targeted)** | **YES** on every `await` / `Await` | Prevents library continuations from marshaling back onto the caller's WinForms/WPF/`System.Web` thread, boosting throughput and preventing library-side deadlocks even if legacy callers use `.Wait()`. |
| **WinForms `Form`/`UserControl`, WPF `Window`/`ViewModel` (UI-bound), Blazor Components** | **NO** (`ConfigureAwait(true)` default) | Resuming after `ConfigureAwait(false)` puts execution on a `ThreadPool` worker thread. The very next line setting `txtCustomer.Text = name`, mutating `BindingList<T>`, or updating `ObservableCollection<T>` throws a cross-thread `InvalidOperationException`! |
| **ASP.NET Core Controllers / Minimal APIs (`net8.0+`)** | **Not required** (no `SynchronizationContext`) | Avoid cluttering app-level ASP.NET Core handlers unless sharing code with desktop/legacy hosts; note that `HttpContext` is **not** thread-safe across parallel `Task.WhenAll` branches regardless of `ConfigureAwait`. |

> **Subtle Pitfall in Multi-Await Methods:** If a method has two `await` statements and the first uses `ConfigureAwait(false)`, if the first task completed *synchronously* (e.g., cached hit), execution is **still on the UI thread**! The second `await` MUST also specify `ConfigureAwait(false)` if library isolation is required.

---

## 4. `SemaphoreSlim` Non-Reentrancy & Lock-Ordering Deadlocks

### Why `SemaphoreSlim(1, 1)` Self-Deadlocks Where `lock` Succeeded
In C# (`lock (_sync)`) and VB.NET (`SyncLock _sync`), `System.Threading.Monitor` is **thread-reentrant**: the same thread can acquire the same lock recursively.

When refactoring synchronous code to `async`, developers replace `lock` with `SemaphoreSlim(1, 1)` because `await` is illegal inside `lock`/`SyncLock`. **However, `SemaphoreSlim` has ZERO thread/async-flow affinity and is strictly non-reentrant!**

```csharp
// SELF-DEADLOCK: OuterAsync holds _gate (count 0 -> waiting forever inside InnerAsync!)
public async Task OuterAsync(CancellationToken ct)
{
    await _gate.WaitAsync(ct);
    try
    {
        await InnerAsync(ct); // <-- Calls _gate.WaitAsync(ct) again in the same async call chain!
    }
    finally { _gate.Release(); }
}
```

### Remedies
1. **Split Public Locked Entry Points from Private Lock-Free Core Helpers:** `OuterAsync` acquires `_gate` and calls `InnerCoreUnsafeAsync` (which assumes the caller already holds `_gate`).
2. **Always Pass `CancellationToken` or Timeout to `WaitAsync`:** Never call parameterless `_gate.WaitAsync()` in production services; pass `(TimeSpan.FromSeconds(30), ct)` so bugs surface as actionable `TimeoutException` stacks rather than silent hung processes.
3. **Guarantee `Release()` Only When `WaitAsync` Succeeded:** Place `await _gate.WaitAsync(ct)` **outside and immediately before** `try { ... } finally { _gate.Release(); }`. Putting `WaitAsync` *inside* `try` releases a semaphore count you never acquired when `ct` cancels `WaitAsync`, throwing `SemaphoreFullException` or breaking mutual exclusion!

---

## 5. EF Core Concurrent `DbContext` Access (`InvalidOperationException`)

### Signature Exception
> `System.InvalidOperationException: A second operation was started on this context instance before a previous operation completed. This is usually caused by different threads concurrently using the same instance of DbContext.`

### Common Root Causes
1. **`Task.WhenAll` Sharing One Scoped `DbContext`:**
   ```csharp
   // CRASHES: Both queries execute concurrently against the same non-thread-safe _db instance
   var ordersTask = _db.Orders.AsNoTracking().ToListAsync(ct);
   var customersTask = _db.Customers.AsNoTracking().ToListAsync(ct);
   await Task.WhenAll(ordersTask, customersTask);
   ```
   **Fix:** Either `await` them sequentially (`await` is usually <2ms on local LAN SQL and avoids doubling connection pool pressure) or inject `IDbContextFactory<AppDbContext>` so each parallel branch creates and disposes its own isolated `DbContext`.
2. **Blazor Interactive Server Components:** Scoped DI in Blazor Server lives for the **entire SignalR circuit**, not a single HTTP request! Two child components rendering concurrently in `OnInitializedAsync` share the same scoped `DbContext` and crash. Always inject `IDbContextFactory<TContext>` in Blazor Server and WinForms/WPF long-lived Presenters.
3. **Missing `await` (`CS4014` / VB `BC42358`):** Calling an async repository method without `await` returns immediately while the `DataReader` stays open on `_db`, causing the very next query in the request to collide with it.

---

## 6. `ObjectDisposedException` After Scope, HttpClient, or Form Closure

### Classic Scenarios & Fixes
1. **Fire-and-Forget `Task.Run` Capturing Request-Scoped Services in ASP.NET Core:**
   - **Why it crashes:** A Controller action calls `_ = Task.Run(() => _emailService.SendReceiptAsync(orderId));` and returns `202 Accepted`. ASP.NET Core immediately disposes the HTTP request `IServiceScope`, disposing `_emailService`'s `DbContext` before `Task.Run` finishes!
   - **Fix:** Enqueue a lightweight message (`orderId`) into a singleton `Channel<T>` consumed by a `BackgroundService` that creates a fresh scope via `IServiceScopeFactory.CreateScope()` (`CreateAsyncScope()`).
2. **WinForms Async Callback Resuming After User Closed the `Form`:**
   - **Why it crashes:** User clicks "Search" (`Await _repo.SearchAsync(...)`) and immediately clicks `[X]` to close the dialog before the slow query returns. When `Await` resumes on the UI thread, the `Form` and child `DataGridView` are already disposed (`IsDisposed == true`), throwing `ObjectDisposedException` when binding results.
   - **Fix:** Tie a form-scoped `CancellationTokenSource` to `OnFormClosing` (`_cts.Cancel()`), pass `_cts.Token` to all async queries, catch `OperationCanceledException`, and guard post-`await` UI mutations with `if (IsDisposed || Disposing) return;` (`If Me.IsDisposed OrElse Me.Disposing Then Return`).

---

## 7. EF Core Change-Tracker Identity Collisions & Headless Deadlock Repro Harness

### Entity Identity Collision (`InvalidOperationException`)
> `The instance of entity type 'InvoiceLine' cannot be tracked because another instance with the same key value for {'Id'} is already being tracked.`

- **Why it happens:** A read query loaded `InvoiceLine(Id=42)` *without* `.AsNoTracking()` (often inside a validation service sharing the same scoped `DbContext`), and the update handler subsequently constructs a brand-new `new InvoiceLine { Id = 42, ... }` DTO-mapped entity and calls `_db.Update(mappedLine)` or `_db.Attach(mappedLine)`.
- **Surgical Fix:**
  1. Default all read-only validation and projection queries to `.AsNoTracking()`.
  2. For updates, load the existing tracked aggregate (`await _db.Invoices.Include(i => i.Lines).FirstOrDefaultAsync(...)`) and mutate its properties (or use `_db.Entry(tracked).CurrentValues.SetValues(dto)`), rather than instantiating detached duplicate key instances.

### Headless Single-Thread `SynchronizationContext` Repro Harness (For `./scratch/` & Unit Tests)
Use this lightweight pump inside a test to deterministically prove `.Result` / `.Wait()` UI deadlocks in `< 500ms` without launching a visible WinForms window:

```csharp
using System.Collections.Concurrent;

public sealed class SingleThreadSyncContext : SynchronizationContext, IDisposable
{
    private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = new();

    public override void Post(SendOrPostCallback d, object? state) => _queue.Add((d, state));

    public void PumpOnCurrentThread(Task rootTask, TimeSpan timeout)
    {
        rootTask.ContinueWith(_ => _queue.CompleteAdding(), TaskScheduler.Default);
        using var cts = new CancellationTokenSource(timeout);
        foreach (var work in _queue.GetConsumingEnumerable(cts.Token))
        {
            work.Callback(work.State);
        }
        rootTask.GetAwaiter().GetResult();
    }

    public void Dispose() => _queue.Dispose();
}
```
When code under test invokes `.Result` on an uncompleted `async` method that omitted `ConfigureAwait(false)`, `PumpOnCurrentThread` never regains control to dequeue the posted continuation and deterministically throws `OperationCanceledException` at `timeout`—proving the exact WinForms/legacy-ASP.NET deadlock before and after your fix!

