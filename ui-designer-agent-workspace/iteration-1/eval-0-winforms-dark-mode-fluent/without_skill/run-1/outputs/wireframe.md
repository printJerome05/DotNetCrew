# Wireframe & Layout Specification — Warehouse Inventory Workbench (.NET 10 WinForms)

## 1. Design Goals
- **Clean Windows 11 Fluent Chrome:** Rounded native title bar honoring Windows Dark Mode, crisp 1px subtle dividers, flat command strip, and high-contrast focus indicators.
- **Zero-Mouse Warehouse Speed:** Clerks can scan a barcode, adjust stock, jump to any SKU, filter low-stock bins, and commit batches purely from the keyboard.
- **High Information Density:** Default `WarehouseCompact` mode uses 24px grid rows (fitting 25–35 SKUs on a 1080p display) with monospace tabular numerals for instant vertical scanning of SKUs, bins, and quantities.

---

## 2. Primary Workbench Wireframe (1366x768+ / 1920x1080)

```text
+----------------------------------------------------------------------------------------------------------+
| [=] Warehouse Inventory — Main Distribution Center (WH-01)                                [_] [O] [X]   |
+----------------------------------------------------------------------------------------------------------+
| File   Inventory   Receive   Cycle Count   Reports   View                                                |
+----------------------------------------------------------------------------------------------------------+
| [ + New SKU (Ctrl+N) ]  [ +/- Adjust (Ctrl+Shift+A) ]  [ Refresh (F5) ]  |  [Search SKU/Barcode Ctrl+K ] |
|                                                                             [Zone: All v] [Low Stock !L] |
|                                                                             [Density: Compact] [Dark F9] |
+----------------------------------------------------------------------------------------------------------+
| QUICK SCAN / ENTRY BAR (F3)  [Scan Mode: Receive (+)]                                                    |
| Barcode/SKU: [ 8801234567890________ ]  Bin: [ A-04-02 ]  Qty: [ +12 ]  Reason: [ PO Receipt v ] [Enter] |
+------------------------------------------------------------------------+---------------------------------+
| INVENTORY GRID (DataGridView - VirtualMode, 24px rows)                 | SKU INSPECTOR (Toggle: F4)      |
|------------------------------------------------------------------------+---------------------------------|
| SKU          | Description               | Bin     | OnHand| Min | St  | SKU-10482                       |
|--------------+---------------------------+---------+-------+-----+-----| Heavy Duty Pallet Wrap 18"      |
| SKU-10480    | Corrugated Box 12x12x12   | A-01-04 |  1,240| 200 | OK  |                                 |
| SKU-10481    | Packing Tape Clear 2"     | A-02-01 |    310| 150 | OK  | [ On Hand ] [ Reserved ] [ Avl ]|
|>SKU-10482    | Heavy Duty Pallet Wrap 18"| A-04-02 |     18|  50 | LOW | [   18    ] [    4     ] [  14 ]|
| SKU-10483    | Thermal Labels 4x6 Roll   | B-01-08 |      0| 100 | OUT |                                 |
| SKU-10484    | Steel Strapping 5/8"      | B-03-02 |     84|  40 | OK  | Quick Adjust (Tab inside panel) |
| SKU-10485    | Corner Protectors 48"     | C-02-05 |    420| 100 | OK  | Delta: [ +24   ] (Enter to log) |
| SKU-10486    | Shrink Film 80ga 20"      | A-04-03 |     22|  30 | LOW | Bin:   [ A-04-02 ]              |
| ...          | ...                       | ...     |   ... | ... | ... | [ Apply (+24) ]  [ History... ] |
|                                                                        |                                 |
|                                                                        | Recent Movements                |
|                                                                        | 11:42  -6  Pick #4419  (J.Lee)  |
|                                                                        | 10:15 +50  PO #90821   (M.Cruz) |
|                                                                        | 08:30  -4  Cycle Adj   (J.Lee)  |
+------------------------------------------------------------------------+---------------------------------+
| 4,812 SKUs | 23 Low | 4 Out | Pending Batch: 3 edits (Ctrl+S to Commit) | F3:Scan F2:Edit F4:Detail | OK |
+----------------------------------------------------------------------------------------------------------+
```

---

## 3. Structural Regions & WinForms Container Hierarchy

| Region | WinForms Control | Dock / Layout | Height / Width (96 DPI Compact) | Keyboard Focus (`F6` cycle) |
| :--- | :--- | :--- | :--- | :--- |
| **Menu Bar** | `MenuStrip` (`mnuMain`) | `Dock.Top` | 24px | `Alt` key mnemonics |
| **Command Bar** | `ToolStrip` (`tsCommands`) | `Dock.Top` | 34px | Region 1 (`Ctrl+K` jumps right to search box) |
| **Quick Scan Strip** | `Panel` (`pnlQuickScan`) + `TableLayoutPanel` | `Dock.Top` | 40px | Region 2 (`F3` focuses Barcode input) |
| **Main Workspace** | `SplitContainer` (`splitMain`) | `Dock.Fill` | Flexible (`Panel2` default 310px, collapsible via `F4`) | Region 3 (Grid) -> Region 4 (Inspector) |
| **Inventory Grid** | `DataGridView` (`dgvInventory`) | `Dock.Fill` inside `Panel1` | 24px rows / 28px header | Region 3 (default initial focus on app load) |
| **SKU Inspector** | `Panel` (`pnlInspector`) | `Dock.Fill` inside `Panel2` | 310px width (`Panel2Collapsed` toggles cleanly) | Region 4 (optional quick adjust & audit trail) |
| **Status Bar** | `StatusStrip` (`ssMain`) | `Dock.Bottom` | 24px | Non-focusable (live status & shortcut legend) |

---

## 4. High-Density DataGridView Column Blueprint

| Col # | Header | Data Type | Font | Alignment | Width (96 DPI) | Editable? | Notes |
| :---: | :--- | :--- | :--- | :--- | :---: | :---: | :--- |
| 0 | `SKU` | `string` | Mono 9pt | Left | 115px | No | Primary identifier, monospace for instant alignment |
| 1 | `Description` | `string` | UI 9pt | Left | Fill (min 220px) | No | Truncated with ellipsis + tooltip on hover |
| 2 | `Bin` | `string` | Mono 9pt | Left | 88px | `F2` | Warehouse aisle-rack-shelf (`A-04-02`) |
| 3 | `On Hand` | `int` | Mono 9pt Bold | Right | 76px | `F2` / `+` `-` | Right-aligned tabular digits |
| 4 | `Min` | `int` | Mono 9pt | Right | 62px | No | Reorder threshold |
| 5 | `Status` | `enum` | UI 8.5pt Bold | Center | 78px | No | Semantic pill painted in `CellPainting` (`OK` / `LOW` / `OUT`) |
| 6 | `Updated` | `DateTime` | Mono 8.5pt | Right | 92px | No | `HH:mm` today or `MM-dd` prior |

---

## 5. Key Clerk Workflows (Keyboard-Only Paths)

### Flow A: Rapid Barcode Receiving (Zero Mouse)
1. Clerk presses **`F3`** (or scans barcode with HID scanner configured with `F3` prefix).
2. Focus lands in `txtScanSku`; scanner enters `8801234567890` + `CR (Enter)`.
3. App resolves SKU -> highlights matching row in `dgvInventory` -> auto-moves cursor to `txtScanQty` (pre-filled with `1`, fully selected so typing overwrites immediately).
4. Clerk types `12` and hits **`Enter`**.
5. Row updates optimistically (staged in Pending Batch counter in StatusStrip), brief subtle success flash on the Quick Scan border, and focus returns immediately to `txtScanSku` ready for the next scan.
6. Clerk presses **`Ctrl+S`** when pallet is done to commit the batch transactionally.

### Flow B: Inline Cycle Count Adjustment
1. Clerk presses **`Ctrl+K`**, types `10482`, presses **`Enter`** -> grid filters and selects `SKU-10482` with focus on the grid.
2. Clerk presses **`F2`** -> enters edit mode directly on the `On Hand` cell (or presses **`+`** / **`-`** for single-unit tweaks).
3. Clerk types `24` and presses **`Enter`** -> validates non-negative integer, commits edit to batch, moves selection down one row for rapid bin-by-bin cycle counting.
4. Clerk presses **`Esc`** to clear filter and resume full view.

---

## 6. UI States & Visual Behavior

| State | Visual Treatment (Light & Dark) |
| :--- | :--- |
| **Default Selected Row** | `GridRowSelected` fill + 3px left `AccentDefault` bar painted in Col 0 so active row is unmistakable even in peripheral vision. |
| **Dirty / Uncommitted Row** | Subtle `WarningBg` tint on the edited `On Hand` cell + amber dot indicator until `Ctrl+S` commits. |
| **Validation Error** | `DangerFg` border around offending input/cell + concise inline message in Quick Scan strip (never blocking modal `MessageBox` during rapid scanning unless critical). |
| **Empty Search Result** | Centered subtle overlay inside `dgvInventory` bounds: *"No SKUs match 'XYZ'. Press Esc to clear filter or Ctrl+N to create."* |
| **High Contrast OS Mode** | `AppTheme` automatically bails out when `SystemInformation.HighContrast == true`, preserving Windows system accessibility colors. |
