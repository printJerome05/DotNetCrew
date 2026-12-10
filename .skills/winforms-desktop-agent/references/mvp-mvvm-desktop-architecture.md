# MVP & Modern MVVM Architecture for WinForms Desktop Apps

## Table of Contents
1. [Choosing Passive View MVP vs Modern WinForms MVVM](#1-choosing-passive-view-mvp-vs-modern-winforms-mvvm)
2. [Passive View MVP Pattern (C# & VB.NET Complete Blueprint)](#2-passive-view-mvp-pattern-c--vbnet-complete-blueprint)
3. [Modern .NET 8/9/10 WinForms MVVM (`DataContext`, `Command`, `BindingSource`)](#3-modern-net-8910-winforms-mvvm-datacontext-command-bindingsource)
4. [Keyboard-First Enterprise UX (`TabIndex`, `ErrorProvider`, `AutoValidate`)](#4-keyboard-first-enterprise-ux-tabindex-errorprovider-autovalidate)
5. [High-Performance `DataGridView` (`DoubleBuffered` & `VirtualMode` for 100k+ Rows)](#5-high-performance-datagridview-doublebuffered--virtualmode-for-100k-rows)
6. [DevExpress, Telerik, Syncfusion & RDLC ReportViewer Integration](#6-devexpress-telerik-syncfusion--rdlc-reportviewer-integration)

---

## 1. Choosing Passive View MVP vs Modern WinForms MVVM

| Architecture | Target Frameworks | Best Fit | Testability |
| :--- | :--- | :--- | :--- |
| **Passive View MVP** | `.NET Framework 4.7.2/4.8` AND `.NET 8/9/10` (C# & VB.NET) | Existing "God Form" strangler refactors, multi-step dialogs, imperative grid/focus control, mixed legacy & modern apps | Presenter takes `IOrderView` + service interfaces; zero `System.Windows.Forms` reference required in Presenter unit tests! |
| **Modern WinForms MVVM** | `.NET 8/9/10-windows` (`CommunityToolkit.Mvvm`) | Greenfield modern .NET WinForms apps sharing ViewModels with WPF/MAUI, declarative `Control.DataContext` + `Button.Command` | ViewModel inherits `ObservableObject` with `[RelayCommand]`; 100% headless xUnit/NUnit testable |

---

## 2. Passive View MVP Pattern (C# & VB.NET Complete Blueprint)

### Rules of a True Passive View
1. `IOrderView` exposes **primitives and DTOs only**—never `TextBox`, `DataGridViewRow`, or `DialogResult` (unless using a platform-agnostic enum).
2. The `Form` implements `IOrderView`, forwarding UI events to `async Task` methods on the `Presenter` inside safe `try/catch` event handlers.
3. The `Presenter` holds **zero references to `System.Windows.Forms`** so it compiles in a pure class library and runs deterministically in CI unit tests.

### VB.NET Passive View MVP Example
```vbnet
Option Strict On
Option Explicit On
Option Infer On

Imports System.Collections.Generic
Imports System.Threading
Imports System.Threading.Tasks

Public Interface ICustomerCreditView
    Property CustomerCode As String
    Property CreditLimit As Decimal
    WriteOnly Property IsBusy As Boolean
    Sub SetValidationError(fieldName As String, message As String)
    Sub ClearValidationErrors()
    Sub ShowStatusBanner(message As String, isError As Boolean)
End Interface

Public NotInheritable Class CustomerCreditPresenter
    Private ReadOnly _view As ICustomerCreditView
    Private ReadOnly _service As ICustomerCreditService

    Public Sub New(view As ICustomerCreditView, service As ICustomerCreditService)
        _view = view
        _service = service
    End Sub

    Public Async Function SaveCreditLimitAsync(ct As CancellationToken) As Task
        _view.ClearValidationErrors()
        If String.IsNullOrWhiteSpace(_view.CustomerCode) Then
            _view.SetValidationError(NameOf(ICustomerCreditView.CustomerCode), "Customer code is required.")
            Return
        End If
        If _view.CreditLimit < 0D Then
            _view.SetValidationError(NameOf(ICustomerCreditView.CreditLimit), "Credit limit cannot be negative.")
            Return
        End If

        _view.IsBusy = True
        Try
            Await _service.UpdateLimitAsync(_view.CustomerCode.Trim(), _view.CreditLimit, ct)
            _view.ShowStatusBanner("Credit limit saved.", isError:=False)
        Finally
            _view.IsBusy = False
        End Try
    End Function
End Class
```

---

## 3. Modern .NET 8/9/10 WinForms MVVM (`DataContext`, `Command`, `BindingSource`)

In `.NET 8+`, `Control.DataContext` cascades down the control tree just like WPF, and `ButtonBase.Command` / `ToolStripItem.Command` binds directly to `System.Windows.Input.ICommand`:

```csharp
// ViewModel (CommunityToolkit.Mvvm)
public sealed partial class StockAdjustmentViewModel(IInventoryService service) : ObservableObject
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CommitAdjustmentCommand))]
    private string _sku = string.Empty;

    [ObservableProperty]
    private BindingList<StockLotDto> _lots = [];

    private bool CanCommit() => !string.IsNullOrWhiteSpace(Sku);

    [RelayCommand(CanExecute = nameof(CanCommit), IncludeCancelCommand = true)]
    private async Task CommitAdjustmentAsync(CancellationToken ct)
    {
        var updated = await service.CommitAsync(Sku, Lots, ct);
        Lots = new BindingList<StockLotDto>(updated.ToList());
    }
}
```

**WinForms DataBinding Gotchas:**
- **Use `BindingSource` as the intermediary:** Bind `TextBox`, `ComboBox`, and `DataGridView` to a `BindingSource` component, and set `bindingSource.DataSource = ViewModel` at runtime (`OnLoad`) rather than binding controls directly to raw CLR objects—`BindingSource` handles currency management, empty lists, and `ResetBindings(false)` cleanly.
- **`ObservableCollection<T>` vs `BindingList<T>`:** Classic WinForms `DataGridView` listens to `IBindingList.ListChanged`, **NOT** WPF's `INotifyCollectionChanged`! Binding an `ObservableCollection<T>` directly to a WinForms `DataGridView` causes added/removed items to never appear in the grid! Always use `BindingList<T>` (or wrap in `SortableBindingList<T>`).
- **Immediate Property Push:** Default WinForms text/numeric bindings use `DataSourceUpdateMode.OnValidation` (updating only when focus leaves the control). For search boxes, checkboxes, `ComboBox.SelectedValue`, or `[NotifyCanExecuteChangedFor]` buttons, explicitly set `DataSourceUpdateMode.OnPropertyChanged`!

---

## 4. Keyboard-First Enterprise UX (`TabIndex`, `ErrorProvider`, `AutoValidate`)

1. **Deterministic `TabIndex` Matrix:** Assign sequential `TabIndex` values per container (`0, 1, 2, ...`) matching visual reading order. Set `TabStop = false` on decorative panels or read-only summary boxes so `Tab` never lands in invisible dead zones.
2. **Never Trap Users on Cancel (`AutoValidate` Trap!):**
   - By default, `Form.AutoValidate` is `EnablePreventFocusChange`. If a `Validating` handler sets `e.Cancel = true`, the user **cannot click the Cancel button or the window `[X]` close button**!
   - Always set `this.AutoValidate = AutoValidate.EnableAllowFocusChange;` on the `Form` and `this.btnCancel.CausesValidation = false;`, then call `if (!this.ValidateChildren()) return;` inside `btnSave_Click`!
3. **`ErrorProvider` Craft:** Set `errProvider.BlinkStyle = ErrorBlinkStyle.NeverBlink` (blinking icons distract operators and waste timer ticks) and reserve `Padding` (`IconPadding` of `4`–`6` px or a dedicated 24px column in `TableLayoutPanel`) so the red error glyph never overlaps neighboring controls.
4. **Form-Wide Shortcuts:** Enable `this.KeyPreview = true` and override `ProcessCmdKey(ref Message msg, Keys keyData)` (or `OnKeyDown`) to wire standard productivity keys (`Ctrl+S` Save, `F5` Refresh, `F2` Edit/Lookup, `Esc` Cancel when no dropdown is open).

---

## 5. High-Performance `DataGridView` (`DoubleBuffered` & `VirtualMode` for 100k+ Rows)

Standard `DataGridView` flickers on resize/scroll and freezes for 10+ seconds when bound to >10,000 rows with `AutoSizeColumnsMode.AllCells`:

1. **Enable Double Buffering (Zero Flicker):** `Control.DoubleBuffered` is `protected` on `DataGridView`. Either create a tiny reusable `BufferedDataGridView : DataGridView` setting `this.DoubleBuffered = true;` in its constructor, or enable it once in `OnLoad` (outside `InitializeComponent()`!) when not running over slow Remote Desktop if desired:
   ```csharp
   typeof(DataGridView)
       .GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
       ?.SetValue(dgvOrders, true, null);
   ```
2. **Ban `AutoSizeColumnsMode.AllCells` on Large Datasets:** Measuring 50,000 cell strings synchronously on the UI thread takes seconds. Use `AutoSizeColumnsMode.DisplayedCells` or explicit `Fill` / pixel widths.
3. **`VirtualMode = true` for 10,000 to 1,000,000+ Rows:**
   - Set `dgvLedger.VirtualMode = true;` and `dgvLedger.RowCount = _backingRows.Count;`.
   - Handle `CellValueNeeded` to supply `e.Value = _backingRows[e.RowIndex].Amount;` on demand—rendering 250,000 rows in **< 25 milliseconds** with tiny memory footprint!

---

## 6. DevExpress, Telerik, Syncfusion & RDLC ReportViewer Integration

- **Check Installed NuGet / Assembly References First:** Never invent third-party namespaces (`DevExpress.XtraEditors`, `Telerik.WinControls.UI`, `Syncfusion.Windows.Forms`) unless verified in `.csproj`/`.vbproj`/`packages.config`.
- **DevExpress (`GridControl` / `GridView`) & Telerik (`RadGridView`):**
  - Keep grid layout tweaks wrapped in `gridView.BeginUpdate()` / `gridView.EndUpdate()` (or `BeginDataUpdate()` / `EndDataUpdate()`) so sorting/grouping recalculations happen once instead of per property assignment.
  - Respect skin/DPI managers (`WindowsFormsSettings.SetDPIAware()` / `PerMonitorDpiAware` in DevExpress startup before `Application.Run`).
- **RDLC / `ReportViewer` (`ReportViewerCore.WinForms` on .NET 8+ or `Microsoft.ReportingServices.ReportViewerControl.Winforms` on `.NET Fx`):**
  - Fetch the SQL/Dapper report dataset **asynchronously on a background thread** (`await LoadReportRowsAsync(ct)`) while showing a non-blocking progress indicator, then bind `new ReportDataSource("InvoiceDataSet", rows)` and call `reportViewer.RefreshReport()` on the UI thread.
