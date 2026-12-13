# Desktop Engineering Handoff Spec — WinForms Fluent & Dark Mode Modernization (.NET 10)

## 1. Objective & Scope
Modernize the existing C# WinForms warehouse inventory desktop application (already upgraded to `net10.0-windows`) with:
1. **Windows 11 Fluent aesthetics** (clean surfaces, typography, rounded window corners, modern flat chrome).
2. **Native Dark Mode + Light Mode + System sync** leveraging .NET 10 WinForms `Application.SetColorMode` and Windows DWM interop.
3. **High-density, zero-mouse keyboard entry** tailored for warehouse clerks and USB HID barcode scanners.
4. **Zero `.Designer.cs` breakage** — all theming and role assignment happens outside `InitializeComponent()`.

**Deliverables in this package:**
- `design-tokens.json` — Single source of truth for Light/Dark colors, typography, density metrics, and keyboard shortcuts.
- `AppTheme.cs` — Drop-in .NET 10 WinForms theming engine (`AppTheme`, `ThemePalette`, `DensityMetrics`, `FluentToolStripRenderer`, DWM interop, cached Font pool).
- `wireframe.md` — ASCII layout blueprint, container hierarchy, DataGridView column sizing, and clerk keyboard flows.
- `wireframe.html` — Interactive Light/Dark & Compact/Standard visual reference (open directly in any browser).

---

## 2. Project Configuration (`.csproj`) & Bootstrap (`Program.cs`)

### 2.1 `.csproj` Settings
Ensure the WinForms project enables PerMonitorV2 High-DPI scaling and Windows 10/11 target APIs:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>
    <ApplicationDefaultFont>Segoe UI, 9pt</ApplicationDefaultFont>
  </PropertyGroup>
</Project>
```

> **Note:** Setting `ApplicationHighDpiMode` to `PerMonitorV2` ensures multi-monitor warehouse setups (e.g., 100% 1080p packing station + 150% laptop screen) scale crisply without blurriness.

### 2.2 `Program.cs` Startup Sequence
Call `AppTheme.InitializeApplication(...)` immediately after `ApplicationConfiguration.Initialize()` and **before** constructing any `Form`:

```csharp
using InventoryApp.UI.Theming;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Load saved user preference (default: ThemeMode.System, DensityMode.WarehouseCompact)
        ThemeMode savedTheme = UserSettings.LoadThemeMode();
        DensityMode savedDensity = UserSettings.LoadDensityMode();

        AppTheme.InitializeApplication(savedTheme, savedDensity);

        Application.Run(new InventoryMainForm());
    }
}
```

---

## 3. Designer-Safe Integration Pattern (Never Break `.Designer.cs`)

**Hard Rule:** Do **not** add `AppTheme.Apply(...)`, `.WithRole(...)`, conditionals, or dynamic color assignments inside `InitializeComponent()` in `*.Designer.cs`.

Instead, wire roles in the Form constructor *after* `InitializeComponent()`, and apply the theme in `OnHandleCreated` / `OnLoad` (plus `DpiChanged` for PerMonitorV2 transitions):

```csharp
public partial class InventoryMainForm : Form
{
    public InventoryMainForm()
    {
        InitializeComponent();

        // Assign semantic roles without touching .Designer.cs
        btnCommitBatch.WithRole(ControlRole.PrimaryAction);
        pnlQuickScan.WithRole(ControlRole.SubtlePanel);
        pnlInspector.WithRole(ControlRole.CardPanel);
        txtScanSku.WithRole(ControlRole.MonoData);
        lblInspectorSku.WithRole(ControlRole.HeaderLabel);
        lblOnHandKpi.WithRole(ControlRole.KpiValue);
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        AppTheme.Apply(this);
        dgvInventory.Focus(); // Land clerk directly in grid
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        AppTheme.Apply(this); // Re-scale row heights & toolbar heights cleanly
    }
}
```

`AppTheme.Apply(this)` checks `LicenseManager.UsageMode` and `Site.DesignMode`, so inherited forms and custom UserControls remain 100% openable in the Visual Studio WinForms Designer.

---

## 4. Control-by-Control Implementation Notes

### 4.1 High-Density `DataGridView`
- **Performance:** Keep `VirtualMode = true` (or `BindingSource` with `RaiseListChangedEvents` suspended during bulk reloads). `AppTheme` automatically enables `DoubleBuffered = true` to eliminate scroll flicker.
- **Row Selection Bar (Accent Cue):** In `dgvInventory.CellPainting`, paint a 3px left bar on Column 0 for the selected row using `AppTheme.Current.AccentDefault` so clerks can track the active row from peripheral vision while scanning physical shelves.
- **Status Pills (`OK` / `LOW` / `OUT`):** Paint status badges inside `CellPainting` using `ThemePalette` semantic colors (`SuccessBg`/`SuccessFg`, `WarningBg`/`WarningFg`, `DangerBg`/`DangerFg`) with 3px rounded rectangles—avoid embedding bitmap images that fail to adapt between Light/Dark themes and DPI scales.
- **Monospace Columns:** Set `DefaultCellStyle.Font = AppTheme.GetFont(9.0f, FontStyle.Regular, monospace: true)` on `SKU`, `Bin`, `On Hand`, and `Min` columns, and `Alignment = DataGridViewContentAlignment.MiddleRight` on numeric columns.
- **Grid Row Height:** 24px logical (`WarehouseCompact`) / 32px logical (`Standard`), automatically multiplied by `DeviceDpi / 96f`.

### 4.2 Windows 11 Title Bar, Corners & Backdrops
- `AppTheme.ApplyNativeWindowChrome` calls `DwmSetWindowAttribute` for:
  - `DWMWA_USE_IMMERSIVE_DARK_MODE (20)` — dark title bar & caption buttons matching `AppTheme.IsDark`.
  - `DWMWA_WINDOW_CORNER_PREFERENCE (33)` — `DWMWCP_ROUND` on Windows 11.
- **Why solid Fluent surfaces instead of full-client Mica/Acrylic:** WinForms GDI/User32 controls (`DataGridView`, `TextBox`, `ComboBox`) paint opaque client areas and suffer visual artifacts or CPU overhead over translucent DWM backdrops. Using native dark DWM chrome + exact Windows 11 Fluent surface tokens (`#202020` / `#2B2B2B` dark, `#F3F3F3` / `#FFFFFF` light) delivers crisp Fluent visuals at full native WinForms speed.

### 4.3 `MenuStrip`, `ToolStrip`, and `StatusStrip`
- `AppTheme` assigns `FluentToolStripRenderer`, eliminating legacy Windows 7 blue gradients and 3D borders.
- Keep toolbar icons monochrome SVG-rasterized at 16px/24px/32px (or Segoe Fluent Icons / Segoe MDL2 Assets font glyphs) tinted with `AppTheme.Current.TextPrimary` so icons stay crisp in both Light and Dark modes without duplicating PNG asset packs.

### 4.4 `SplitContainer` & Collapsible Inspector (`F4`)
- Bind `F4` to `splitMain.Panel2Collapsed = !splitMain.Panel2Collapsed`.
- Persist `SplitterDistance` and `Panel2Collapsed` in per-user settings so clerks on smaller 1366x768 packing-station monitors keep maximum grid width.

---

## 5. High-Density Keyboard Engineering Spec

### 5.1 Centralized Shortcut Dispatch (`ProcessCmdKey`)
Override `ProcessCmdKey(ref Message msg, Keys keyData)` in `InventoryMainForm` instead of scattering `KeyDown` handlers across child controls. This guarantees shortcuts work predictably regardless of which child control currently holds focus:

| Shortcut | Behavior | Guard Condition |
| :--- | :--- | :--- |
| `Ctrl+K` | Focus & select all text in Quick Search (`txtSearch`) | Always active |
| `F2` | Begin edit on `On Hand` cell of selected row | Only when grid has a selected row and not already editing |
| `F3` | Focus & select all text in Quick Scan SKU box (`txtScanSku`) | Always active |
| `F4` | Toggle right-hand SKU Inspector (`splitMain.Panel2Collapsed`) | Always active |
| `F5` | Async reload inventory (`CancellationToken`-backed, non-blocking UI) | Debounce if reload already in flight |
| `F6` | Cycle focus across top-level regions: Search -> Quick Scan -> Grid -> Inspector | Always active |
| `F8` | Toggle `DensityMode.WarehouseCompact` <-> `DensityMode.Standard` | Always active |
| `F9` | Cycle `ThemeMode`: `System` -> `Dark` -> `Light` | Always active |
| `Ctrl+S` | Commit staged batch adjustments asynchronously | Only when `PendingEdits > 0` |
| `Alt+L` | Toggle Low Stock / Out-of-Stock filter | Always active |
| `Esc` | 1st press: cancel active cell edit; 2nd press: clear search filter & return focus to grid | Context-sensitive |
| `+` / `-` | Stage `+1` / `-1` on selected row's `On Hand` | **Only** when focus is on `dgvInventory` and `!dgvInventory.IsCurrentCellInEditMode` |

### 5.2 USB HID Barcode Scanner Compatibility
- Warehouse USB scanners emulate rapid keyboard typing followed by `Enter` (`Keys.Return`) or `Tab`.
- **Enter-to-Advance in Quick Scan Strip:**
  - `txtScanSku` `KeyDown(Enter)` -> Suppress beep (`e.SuppressKeyPress = true`), look up SKU, highlight row in `dgvInventory`, move focus to `txtScanQty` with `SelectAll()`.
  - Optional **"Auto-Increment (+1) Scan Mode" checkbox**: when checked, scanning a barcode immediately stages `+1` and clears `txtScanSku` for continuous rapid-fire pallet scanning with zero extra keystrokes.
- **No Blocking Modals on Scan Error:** If a barcode is unknown, play `SystemSounds.Exclamation`, show an inline red status banner in `pnlQuickScan` (`DangerBg`/`DangerFg`), select all text in `txtScanSku` so the next scan overwrites it, and keep focus uninterrupted.

### 5.3 Tab Order & Focus Visibility
- Enforce strict left-to-right, top-to-bottom `TabIndex` inside `pnlQuickScan`: `txtScanSku` (0) -> `txtScanQty` (1) -> `cmbReason` (2) -> `btnApplyScan` (3).
- Set `TabStop = false` on read-only KPI labels and decorative panels so `Tab` never wastes keystrokes.
- Ensure every focusable button and input shows a clear 2px `FocusRing` (`#005FB8` light / `#60CDFF` dark) when reached via keyboard.

---

## 6. Resource Safety, Accessibility & Performance Guardrails

1. **Zero GDI+ Handle Leaks:**
   - All shared `Font` instances come from `AppTheme.GetFont(...)` and are cached centrally and disposed on `Application.ApplicationExit`. Individual controls must **never** call `new Font(...)` inside `Paint` or `CellPainting` without `using`.
   - Every `Pen` and `SolidBrush` created in `CellPainting` or `FluentToolStripRenderer` must be wrapped in `using` (or cached and disposed on theme change).
2. **Windows High Contrast Compliance:**
   - `AppTheme.Apply` exits immediately when `SystemInformation.HighContrast == true`, letting Windows system colors govern visibility.
3. **Color Contrast (WCAG AA):**
   - Primary text on canvas: `#1A1A1A` on `#FFFFFF` (17.4:1 light), `#F3F3F3` on `#202020` (14.8:1 dark).
   - Secondary text: `#5C5C5C` on `#FFFFFF` (6.6:1 light), `#C5C5C5` on `#202020` (9.6:1 dark).
   - Status badges all exceed 4.5:1 contrast in both Light and Dark palettes.
4. **Async UI Thread Discipline:**
   - Keep `F5` refresh and `Ctrl+S` batch commit fully `async`/`await` with `CancellationToken` support; show non-blocking progress in `StatusStrip` rather than freezing the WinForms message pump.

---

## 7. Engineering Verification & QA Acceptance Checklist

- [ ] **Designer Safety:** Open `InventoryMainForm.cs` in Visual Studio WinForms Designer — zero exceptions, zero modified `.Designer.cs` color dumps.
- [ ] **Theme Coverage:** Toggle `System`, `Light`, and `Dark` (`F9`) — verify DWM title bar, MenuStrip, ToolStrip dropdowns, Quick Scan inputs, DataGridView headers/rows/scrollbars, Inspector cards, and StatusStrip all update with zero leftover white boxes or unreadable text.
- [ ] **OS Live Sync:** With mode set to `System`, switch Windows 11 Personalization Light <-> Dark and confirm open forms repaint automatically without restarting.
- [ ] **High Contrast:** Enable Windows High Contrast theme and confirm `AppTheme` yields to system contrast colors.
- [ ] **Zero-Mouse Clerk Benchmark:** Complete a 10-SKU receive + 5-SKU cycle count adjustment + batch commit using **keyboard only** (no mouse clicks).
- [ ] **High-DPI Multi-Monitor:** Drag the window between a 100% (96 DPI) and 150% (144 DPI) monitor — verify row heights, toolbar height, and fonts rescale cleanly without clipped text.
- [ ] **GDI Handle Stability:** Open Task Manager -> Details -> GDI Objects, toggle Light/Dark and Compact/Standard 20 times and scroll 5,000 rows — GDI handle count must remain flat (no upward drift).
