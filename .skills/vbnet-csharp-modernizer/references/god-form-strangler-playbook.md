# Untangling Legacy WinForms "God Forms" — Strangler Fig Playbook

Many real-world VB.NET and C# WinForms applications accumulate 2,000–10,000 lines inside a single `FrmOrderEntry.vb` (or `Form1.cs`), mixing `Button_Click` UI events, global `Module` variables, business rules, Excel exports, and raw `SqlCommand` queries. Here is the safe, zero-regression extraction method.

---

## 1. Read-Only Reconnaissance Map (Do This in `./scratch/` First!)

Before moving a single line of code, map the form inside `.skills/vbnet-csharp-modernizer/scratch/`:
1. **Event Entry Points:** List every `Handles ...` (VB) or `+=` (C#) event handler.
2. **Hidden State:** List form-level fields, `Tag` properties storing objects/IDs, `Module1.vb` global variables (`gCurrentUserId`, `gConnStr`), and `My.Forms` default-instance references.
3. **External Side Effects:** Flag every `SqlConnection`, file system write, `MessageBox.Show`, `Cursor = Cursors.WaitCursor`, and `Application.DoEvents()` call.
4. **Designer Integrity Check:** Confirm `*.Designer.vb`/`*.Designer.cs` is untouched and clean before starting.

---

## 2. The 5-Step Safe Seam Extraction Sequence

### Step 1: Isolate Global State Behind a Context Interface
Replace direct reads of `ModuleGlobals.CurrentUser` or `ConfigurationManager.ConnectionStrings("Main")` inside the form with constructor-injected interfaces (`IUserSession`, `IDbConnectionFactory`). Keep a thin parameterless default constructor ONLY if Visual Studio Designer needs to open a base form or inherited form cleanly.

### Step 2: Extract Pure Calculations First (Zero UI / Zero DB)
Identify tax calculations, discount tiers, status transitions, and input validation rules buried inside `btnSave_Click`. Move them into pure functions (`InvoiceCalculator`, `OrderValidator`) with **zero `System.Windows.Forms` references** and immediately lock them down with unit tests via `qa-testing-agent`.

### Step 3: Extract Data Access Behind a Parameterized Repository
Pull every inline `SqlConnection` / `SqlDataAdapter` / `DataTable` query out of the Form into a dedicated repository (`IOrderRepository` -> `SqlOrderRepository`) with:
- Nested `Using` blocks for deterministic disposal,
- Typed `SqlParameter` (zero string concatenation, zero `AddWithValue`),
- Async I/O methods (`Async Function SaveOrderAsync(dto As SaveOrderRequest, ct As CancellationToken) As Task(Of Integer)`).

### Step 4: Introduce a Passive View (`IOrderEntryView`) + Headless `OrderEntryPresenter`
Keep the Form thin:
- **Form (`FrmOrderEntry.vb`)** implements `IOrderEntryView`: reads/writes textboxes, `BindingSource`, `ErrorProvider`, `Cursor`, and delegates button clicks to `_presenter`.
- **Presenter (`OrderEntryPresenter.vb` or `.cs`)**: orchestrates validation -> repository -> view updates. Has **zero** reference to `System.Windows.Forms`, making it 100% unit-testable in milliseconds!
- **Eliminate `Application.DoEvents()`:** Legacy forms often use `DoEvents()` inside synchronous loops to keep UI painting—this causes catastrophic re-entrancy bugs (users clicking "Save" twice mid-transaction!). Replace with `Async`/`Await`, disable action buttons in `Try`, and re-enable in `Finally` with an `IsDisposed` guard.

### Step 5: Incremental Strangler Slice by Slice
Do NOT try to refactor 15 buttons in one giant PR! Extract **one workflow slice at a time** (e.g., `LoadOrder` -> `SaveOrder` -> `PrintReceipt` -> `VoidOrder`), verifying compilation, Designer loadability (`Test-WinFormsDesignerSafety.ps1`), and characterization tests after each slice.
