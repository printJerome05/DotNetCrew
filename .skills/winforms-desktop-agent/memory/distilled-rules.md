# Distilled Rules — `winforms-desktop-agent`

Curated high-signal WinForms & WPF desktop engineering rules. Hard budget: **<= 120 lines**.

- **Designer Purity:** Keep `InitializeComponent()` inside `*.Designer.cs` and `*.Designer.vb` strictly limited to Designer-serializable statements—no conditionals, loops, DI lookups, or SQL queries, otherwise Visual Studio Designer fails to open the form or drops manual statements on re-serialization.
- **Design-Time Guard:** Custom `UserControl` constructors and `Load` handlers must guard runtime-only calls with `LicenseManager.UsageMode == LicenseUsageMode.Designtime` (not `this.DesignMode` alone, which returns `false` for nested child controls).
- **Zero UI-Thread Blocking:** Never call `.Result`, `.Wait()`, or `.GetAwaiter().GetResult()` inside WinForms/WPF event handlers—`WindowsFormsSynchronizationContext` deadlocks immediately when awaiting tasks that capture context.
- **Form Lifetime Cancellation:** Tie long-running async operations on a Form to a form-owned `CancellationTokenSource` cancelled and disposed in `FormClosing` / `Dispose(bool)` so post-close callbacks never throw `ObjectDisposedException`.
- **Cross-Thread Safety:** Marshal background updates to controls via `InvokeRequired` + `BeginInvoke` (or `IProgress<T>` created on the UI thread), and check `IsDisposed || !IsHandleCreated` before touching controls.
- **GDI+ Handle Budget:** Always dispose dynamically created `Font`, `Pen`, `Brush`, `Bitmap`, `Icon`, `Graphics`, and removed `Control` instances to stay well below Windows' 10,000 GDI/USER handle crash limit.
- **PerMonitorV2 High-DPI:** Prefer `TableLayoutPanel`, `FlowLayoutPanel`, `Dock`, `Anchor`, and `AutoSize` over pixel-hardcoded coordinates; keep `AutoScaleMode.Dpi` consistent across Forms and UserControls.
- **MVP / MVVM Separation:** Extract validation, formatting, and persistence out of `Form.cs`/`Form.vb` code-behind into Passive-View `IView` + `Presenter` (or `CommunityToolkit.Mvvm` ViewModel on .NET 8+ WinForms/WPF) so logic is unit-testable headless.
- **High-Row Grids:** Enable double-buffering and `VirtualMode` (or paged `BindingSource`) on `DataGridView` instances displaying more than ~1,000 rows to eliminate flicker and UI stalls.
- **Keyboard-First Business UX:** Always assign coherent `TabIndex` ordering, `AcceptButton`/`CancelButton`, mnemonic `&` labels, and `ErrorProvider` inline feedback on data-entry forms.
- **Never Trim Desktop UI:** Flag `<PublishTrimmed>true</PublishTrimmed>` as a defect on WinForms/WPF projects because runtime reflection in `BindingSource`, `PropertyDescriptor`, and Designer resources breaks when trimmed.
