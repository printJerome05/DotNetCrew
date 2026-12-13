# Screen & Component Handoff Specification — `FrmInventoryMain` (`.NET 10` WinForms)

> **Handoff Target:** `winforms-desktop-agent` (Pod 04) for Designer-safe WinForms MVP implementation + `qa-testing-agent` (Pod 08) for headless Presenter & FlaUI smoke tests.
> **Boundary Rule:** `ui-designer-agent` has intentionally **NOT** edited any `*.Designer.cs` file. All Visual Studio Designer serialization, `InitializeComponent()` wiring, and `Test-WinFormsDesignerSafety.ps1` checks remain owned by `winforms-desktop-agent`.

---

## 1. Screen Identity & Single-Source Design Artifacts
- **Primary Form / View Contract:** `FrmInventoryMain.cs` implementing `IInventoryLedgerView` (Passive View MVP)
- **Single-Source Tokens (W3C DTCG):** [`tokens.json`](./tokens.json) (`Fluent2`, `density: compact`, `Light` / `Dark` / `HighContrast`)
- **Generated Palette & Spacing Constants:** [`AppTheme.cs`](./AppTheme.cs) *(deterministic output of `Convert-DesignTokens.ps1 -Targets winforms-cs -Namespace InventoryApp.UI.Theming` — never hand-edit; re-generate whenever `tokens.json` changes)*
- **WinForms `.NET 10` Theme Walker & Cached GDI+ Fonts:** [`AppThemeApplicator.cs`](./AppThemeApplicator.cs)
- **Interactive Prototype Canvas:** [`inventory-prototype-canvas.html`](./inventory-prototype-canvas.html)
- **Design Brief & Structural Wireframe:** [`design-brief-wireframe.md`](./design-brief-wireframe.md)

---

## 2. `.NET 10` WinForms Native Dark Mode Bootstrap (`Program.cs`)
On **`.NET 10`** (`net10.0-windows`), `Application.SetColorMode` is **stable** (no `#pragma warning disable WFO5001` or `<NoWarn>WFO5001</NoWarn>` required—that warning applied only to `.NET 9`).

Call `Application.SetColorMode(...)` **before** `ApplicationConfiguration.Initialize()` and before instantiating any `Form`:

```csharp
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // SystemColorMode.System (default) | SystemColorMode.Dark | SystemColorMode.Classic
        // Persist user override in local user settings if desired; defaults to Windows OS theme.
        Application.SetColorMode(SystemColorMode.System);
        ApplicationConfiguration.Initialize();
        Application.SetDefaultFont(AppThemeApplicator.BodyFont);
        Application.Run(new FrmInventoryMain());
    }
}
```

### Handling Legacy WinForms Dark-Mode Gaps
Native `SystemColorMode` themes window title bars, scrollbars, menus, and standard controls, but legacy WinForms controls (`DataGridView`, `ToolStrip`/`StatusStrip`, flat `Button` role variants, `SplitContainer` seams, status banners) require semantic token styling to avoid glaring white headers or unreadable selection rows:
1. Invoke `AppThemeApplicator.Apply(this, DensityMode.Compact);` inside `FrmInventoryMain` constructor **strictly AFTER `InitializeComponent()`** (or in `OnLoad`)—**never** inside `FrmInventoryMain.Designer.cs`.
2. Respect `SystemInformation.HighContrast`: `AppThemeApplicator.ResolvePalette()` automatically switches to `SystemColors` when Windows Contrast Themes are enabled so user accessibility palettes are never overwritten.
3. Cache all GDI+ `Font` instances statically inside `AppThemeApplicator` (`BodyFont`, `BodyStrongFont`, `CaptionFont`, `MonoTabularFont`, etc.)—**never** instantiate `new Font(...)` inside `OnPaint` or `DataGridView.CellFormatting` (prevents WinForms 10,000 GDI handle exhaustion during 8-hour warehouse shifts).

---

## 3. Layout Geometry, Structural Containers & PerMonitorV2 High-DPI Rules
- **Minimum Window Size:** `1024 x 680` logical pixels (`PerMonitorV2` safe across `100%`, `125%`, `150%`, and `200%` DPI).
- **Mandatory Designer Layout Rules (Zero Fixed `(X, Y)` Coordinates):**
  - Root shell: `SplitContainer` (`splShell`, `Orientation = Vertical`, `FixedPanel = Panel1`, `SplitterDistance = 184`, `IsSplitterFixed = true` at runtime, collapsing to `56px` icon-only rail when client width `< 1120px`).
  - Workspace (`splShell.Panel2`): `TableLayoutPanel` (`tlpWorkspace`) with 4 rows:
    1. Row 0 (`AutoSize`): Header `TableLayoutPanel` (Title + Subtitle left, `FlowLayoutPanel` action buttons right, `Padding = 0,0,0,8`).
    2. Row 1 (`AutoSize`): Inline Validation/Status Banner `Panel` (`pnlAlertBanner`, `Visible = false` until triggered; collapses cleanly to `0px` height).
    3. Row 2 (`AutoSize`): Quick-Scan & Filter Toolbar `TableLayoutPanel` (`8px` horizontal gaps between sibling inputs, `Label` stacked `4px` above each control).
    4. Row 3 (`100%` Percent): Inner `SplitContainer` (`splLedgerInspector`, `FixedPanel = Panel2`, `Panel2MinSize = 280`, `SplitterDistance` reserving `312px` for right Quick-Adjust Inspector).
  - Bottom dock: `StatusStrip` (`stsMain`, `Dock = DockStyle.Bottom`).
- **Fluent 2 Geometry & Spacing Values (from `AppTheme` constants):**
  - Outer workspace padding: `AppTheme.SpacingM` (`12px` Compact) / `AppTheme.SpacingL` (`16px` Standard).
  - Sibling controls & label-to-input gap: `AppTheme.SpacingS` (`8px`) / `AppTheme.SpacingXs` (`4px`).
  - Section breaks & internal inspector padding: `AppTheme.SpacingM` (`12px`).
  - Eliminate all legacy 3D `GroupBox` nesting; use `Label` (`Tag = "section-heading"`) + `1px` `Panel` (`Tag = "divider"`).
- **`DataGridView` High-Density Configuration:**
  - `BorderStyle = BorderStyle.None`, `CellBorderStyle = SingleHorizontal`, `RowHeadersVisible = false`, `EnableHeadersVisualStyles = false`, `SelectionMode = FullRowSelect`, `MultiSelect = false`, `DoubleBuffered = true`.
  - Compact row height: `30px` (`36px` Standard); column header height: `32px`.
  - Tag numeric columns (`OnHand`, `Reserved`, `Available`, `ReorderPt`) with `Column.Tag = "tabular-right"` and code columns (`SKU`, `Bin`) with `Column.Tag = "tabular-left"` so `AppThemeApplicator` assigns `MonoTabularFont` and right-alignment automatically.
  - For catalogs exceeding `5,000–10,000` SKUs, bind via `VirtualMode = true` (or `BindingSource` backed by pre-filtered in-memory list) to keep barcode scan lookup under `16ms`.

---

## 4. WinForms Component Mapping & Automation Hooks (`FrmInventoryMain`)
| Slot | Semantic Role | WinForms Control & Key Properties | `Control.Tag` (Theme Role) | `AccessibleName` / FlaUI Test Hook |
| :--- | :--- | :--- | :--- | :--- |
| Left Nav Shell | Primary module switcher | `SplitContainer.Panel1` + stacked `Button` items | `"nav-rail"` / `"nav-item"` / `"nav-item-active"` | `nav-stock-ledger`, `nav-receiving`, `nav-cycle-counts`, `nav-transfers`, `nav-settings` |
| Page Title | View heading | `Label` (`AutoSize = true`) | `"subtitle"` (compact header `20/28` eq.) | `page-title-label` |
| Secondary CTA | Export / Create SKU | `Button` (`FlatStyle.Flat`) | `""` (default secondary) | `export-csv-btn`, `new-sku-btn` |
| Inline Banner | Non-blocking error / confirmation | `Panel` + `Label` + optional Undo `LinkLabel` | `"banner-danger"` / `"banner-success"` | `inventory-status-banner` |
| Barcode / SKU Scan | Primary keyboard entry point | `TextBox` (`PlaceholderText = "Scan or type SKU..."`) | `"barcode-scan"` | `sku-scan-input` |
| Warehouse Filter | Site selector | `ComboBox` (`DropDownStyle = DropDownList`) | `""` | `warehouse-filter-combo` |
| Status Filter | Stock health filter | `ComboBox` (`DropDownStyle = DropDownList`) | `""` | `status-filter-combo` |
| Stock Ledger Grid | High-density SKU table | `DataGridView` (`DoubleBuffered`, `ReadOnly = true`) | `""` (cols `"tabular-left"` / `"tabular-right"`) | `stock-ledger-grid` |
| Inspector Pane | Quick-Adjust side drawer | `SplitContainer.Panel2` + `TableLayoutPanel` | `"inspector-pane"` | `quick-adjust-inspector` |
| Qty Delta Input | Signed integer adjustment | `TextBox` (numeric validation) + `ErrorProvider` | `"tabular"` | `qty-delta-input` |
| Reason Code | Adjustment audit reason | `ComboBox` (`DropDownStyle = DropDownList`) | `""` | `reason-code-combo` |
| Reference / PO # | Optional audit reference | `TextBox` | `"tabular"` | `reference-code-input` |
| Primary CTA | Commit adjustment | `Button` (`AcceptButton` when inspector focused) | `"primary"` | `post-adjustment-btn` |
| Cancel Action | Reset / escape inspector | `Button` (`CancelButton`) | `""` | `cancel-adjustment-btn` |
| Loading Bar | Non-blocking async indicator | `ProgressBar` (`Style = Marquee`, `Height = 3`) | `""` | `ledger-loading-progress` |
| Status Strip | Live counts, theme & shortcuts | `StatusStrip` + `ToolStripStatusLabel` items | `""` | `inventory-status-strip` |

---

## 5. Mandatory 5-State Screen Matrix
| State | Visual & WinForms Control Behavior | Exact Copy (Active Voice, Sentence Case) | Focus & Accessibility Behavior |
| :--- | :--- | :--- | :--- |
| **1. Populated** | `DataGridView` (`30px` compact rows), right-aligned monospace numerics, status cells styled via `AppThemeApplicator.ApplyStatusCellStyle` pairing explicit glyph + text (`✓ In stock`, `▲ Low stock`, `✕ Out of stock`, `↻ On order`). Inspector displays active row metrics. | Domain-real SKU, Bin, and status copy. | Default focus starts in `sku-scan-input`; arrow keys navigate grid; `AccessibleDescription` announces status text. |
| **2. Loading** | `ProgressBar` (`Style = Marquee`, `Height = 3px`) visible above grid; `DataGridView` retains headers and previous/placeholder frame without resizing layout; nav rail and filter controls remain responsive (`CancellationToken` cancels stale queries). | Status strip: `"Loading warehouse inventory..."` | Never show a blocking modal spinner or freeze the UI thread (`async Task` via Presenter). |
| **3. Empty (Zero Data)** | Centered flat empty-state `Panel` (`BackColor = ColorNeutralBackground2`, `1px` border) overlaying grid body with single primary CTA (`Tag = "primary"`). | Heading: `"No inventory items in WH-01 North yet"`<br>Body: `"Add your first SKU or import a bin balance CSV to start tracking stock."`<br>CTA: `"Add first SKU"` | Tab order routes directly to `"Add first SKU"` CTA. |
| **3b. Empty (No Filter Matches)** | Centered inline panel naming active filter criteria + secondary reset action. | Heading: `"No SKUs match 'WH-02 + Out of stock'"`<br>Body: `"Clear active filters or scan another barcode to return to the full ledger."`<br>CTA: `"Clear filters"` | Activating `"Clear filters"` resets dropdowns and returns keyboard focus to `sku-scan-input`. |
| **4. Validation / Error** | Top `pnlAlertBanner` (`Tag = "banner-danger"`) + `ErrorProvider` icon beside `qty-delta-input` + inline danger caption text below field. **Never** call `MessageBox.Show` for field validation. | `"Adjustment (-25) exceeds available stock (12) in bin B-02-01. Enter -12 or select 'Cycle-count override'."` | `AutoValidate = EnableAllowFocusChange` guarantees clerks are never trapped; preserve typed input so clerk can correct a single digit. |
| **5. Submitting / Busy** | Disable `post-adjustment-btn` (re-entrancy guard), preserve fixed `MinimumSize.Width = 148` so layout never jumps, show `3px` marquee progress bar, keep `Cancel` enabled when safe via `CancellationToken`. | Button: `"Posting adjustment..."`<br>Post-success `StatusStrip`: `"Posted -5 on SKU-4410 (Avail: 115) — Ctrl+Z Undo"` | Prevent duplicate DB commits on double-Enter; on completion, clear delta and automatically return focus + select-all to `sku-scan-input`. |

---

## 6. High-Density Warehouse Keyboard Flow & Barcode Scanner Protocol

### Logical `TabIndex` Sequence
1. `0` — `txtSkuScan` (Default form startup focus via `ActiveControl`)
2. `1` — `cboWarehouse`
3. `2` — `cboStatus`
4. `3` — `dgvStockLedger` (Arrow Up/Down selects SKU & updates Inspector live; `Enter` jumps to `txtQtyDelta`)
5. `4` — `txtQtyDelta`
6. `5` — `cboReasonCode`
7. `6` — `txtReferenceCode`
8. `7` — `btnPostAdjustment` (`&Post adjustment`)
9. `8` — `btnCancelAdjustment` (`&Cancel`)
10. `9–10` — Header actions (`btnExportCsv`, `btnNewSku`)
11. `11–15` — Left navigation buttons (reachable via `Alt+1..4` / `Alt+0` without polluting the core entry Tab loop)

### USB HID Barcode Scanner Cycle (< 2 Seconds, Zero Mouse)
1. Clerk pulls scanner trigger -> HID keyboard wedge types `SKU-4418` + `Enter` into `txtSkuScan`.
2. Presenter locates exact SKU (or Bin) match in ledger, selects row, updates Inspector, and shifts focus directly to `txtQtyDelta` with value selected.
3. Clerk keys `-5` and hits `Ctrl+Enter` (or `Enter` inside `txtQtyDelta` when reason code default is accepted).
4. Presenter persists adjustment asynchronously, updates row in place, flashes non-blocking `StatusStrip` confirmation with `Ctrl+Z` undo window, and immediately returns focus to `txtSkuScan` (select-all) for the next item.

### Global Shortcut & Mnemonic Map (`ProcessCmdKey` on `FrmInventoryMain`)
| Shortcut / Mnemonic | Action | Focus Result |
| :--- | :--- | :--- |
| `Ctrl+K` / `F3` | Focus Barcode / SKU scan input | Selects all text in `txtSkuScan` |
| `F2` | Jump to Quantity Delta for selected SKU | Selects all text in `txtQtyDelta` |
| `Ctrl+Enter` / `Ctrl+S` | Post stock adjustment (`&Post adjustment`) | Commits async, returns focus to `txtSkuScan` |
| `Escape` | Cancel unsaved delta / close error / return to scan | Inspector -> Grid -> `txtSkuScan` |
| `Ctrl+Z` | Undo last posted adjustment (within shift undo window) | Restores balance & updates `StatusStrip` |
| `Ctrl+N` | Open New SKU dialog (`&New SKU`) | Modal dialog (`AcceptButton` / `CancelButton`), returns focus to triggering row |
| `F5` | Refresh active warehouse ledger | Preserves selected SKU row if still present |
| `Ctrl+Shift+D` | Toggle Compact (`30px`) / Standard (`36px`) density | Re-applies `AppThemeApplicator.Apply` live |
| `Alt+1`..`Alt+4`, `Alt+0` | Switch Nav Rail modules (`Ledger`, `Receiving`, `Cycle`, `Transfers`, `Settings`) | Focuses primary input of target module |
| `F1` | Open compact Keyboard Shortcut Cheat-Sheet dialog | Dismissible with `Escape` |

---

## 7. Jakob Nielsen's 10 Usability Heuristics Audit
| # | Heuristic | Audit Result for `FrmInventoryMain` | Severity (`0–4`) |
| :--- | :--- | :--- | :---: |
| 1 | **Visibility of System Status** | Live SKU/low/out counts, last sync timestamp, active theme mode, `3px` async progress bar, and post-commit confirmation remain continuously visible in `StatusStrip` and inline banners. | **0** |
| 2 | **Match Between System & Real World** | Uses exact warehouse floor language (`On-hand`, `Reserved`, `Available`, `Bin`, `Cycle count adjustment`, `Post adjustment`) rather than database fields (`QtyDeltaInt`, `IsArchived`). | **0** |
| 3 | **User Control and Freedom** | `AutoValidate.EnableAllowFocusChange` never traps clerks; `Escape` unwinds inspector edits cleanly; `Ctrl+Z` undo reverses accidental adjustments; no modal nag dialogs. | **0** |
| 4 | **Consistency and Standards** | Consistent verbs across button, confirmation, and status (`Post adjustment` -> `Posting adjustment...` -> `Posted -5 on SKU-4410`); native Windows 11 Dark/Light/High Contrast chrome and standard Windows button order (`Post adjustment` left, `Cancel` right). | **0** |
| 5 | **Error Prevention** | `DropDownList` prevents invalid reason/warehouse codes; live `Available` readout sits directly above `Qty delta`; negative over-withdrawal is validated before commit with explicit override path. | **0** |
| 6 | **Recognition Rather Than Recall** | Active row's `SKU`, `Bin`, `On-Hand`, `Reserved`, and `Available` stay visible inside the Inspector while typing; primary shortcuts (`Ctrl+K`, `F2`, `Ctrl+Enter`) are surfaced as subtle inline hints and in `StatusStrip`. | **0** |
| 7 | **Flexibility and Efficiency of Use** | Compact density (`30px` rows) maximizes visible rows; 3-keystroke barcode scan loop eliminates mouse travel; power users can toggle Standard density (`Ctrl+Shift+D`) or Dark/Light mode at any time. | **0** |
| 8 | **Aesthetic and Minimalist Design** | Removed cluttered KPI cards and nested 3D `GroupBox` frames; 90% neutral surfaces let semantic status pills and the single Primary CTA stand out without visual noise. | **0** |
| 9 | **Help Users Recognize, Diagnose, and Recover from Errors** | Danger banner + `ErrorProvider` explain exact violation (`-25` vs `12` available in bin `B-02-01`) and concrete recovery (`Enter -12 or select 'Cycle-count override'`). | **0** |
| 10 | **Help and Documentation** | Inline placeholder hints, concise shortcut badges, tooltips on collapsed nav buttons, and `F1` shortcut overlay eliminate external manual lookups. | **0** |

**Heuristic Audit Summary:** **0 Severity 3–4 findings** (all 10 heuristics scored `0`, ready for engineering handoff).

---

## 8. Conformance Audit & Engineering Handoff Checklist
- [x] Single-source W3C DTCG `tokens.json` authored with `Light`, `Dark`, and `HighContrast` modes + `Compact` default density.
- [x] Deterministic `AppTheme.cs` generated via `Convert-DesignTokens.ps1 -Targets winforms-cs`.
- [x] Companion `AppThemeApplicator.cs` authored with `.NET 10` `Application.IsDarkModeEnabled`, `SystemInformation.HighContrast` fallback, GDI+-safe static cached fonts, dark `ToolStripProfessionalRenderer`, and compact `DataGridView` styling.
- [x] Interactive browser prototype (`inventory-prototype-canvas.html`) verified across `1280px` / `1024px` / `1440px`, `100%–200%` DPI, `Light / Dark / High Contrast`, `Compact / Standard`, and all 5 UI states.
- [x] `Test-DesignConformance.ps1` executed — **45/45 WCAG 2.2 AA contrast checks PASSED**, **0 findings** (see [`conformance-scan.json`](./conformance-scan.json)).
- [ ] **Next Step (`winforms-desktop-agent` Pod 04):**
  1. Add `AppTheme.cs` and `AppThemeApplicator.cs` to `InventoryApp.UI/Theming/`.
  2. Wire `Application.SetColorMode(SystemColorMode.System)` in `Program.cs` before `ApplicationConfiguration.Initialize()`.
  3. Build `FrmInventoryMain.Designer.cs` using only `TableLayoutPanel`, `FlowLayoutPanel`, `SplitContainer`, and `StatusStrip` (zero fixed coordinates, zero `AppTheme` calls inside `InitializeComponent()`).
  4. Call `AppThemeApplicator.Apply(this, DensityMode.Compact)` immediately after `InitializeComponent()`, implement `IInventoryLedgerView` Presenter + `ProcessCmdKey` shortcuts, and run `Test-WinFormsDesignerSafety.ps1` + `dotnet build`.
- [ ] **Next Step (`qa-testing-agent` Pod 08):** Add headless Presenter unit tests for the 5 states + barcode scan loopback and FlaUI desktop smoke tests targeting the `AccessibleName` hooks in Section 4.
