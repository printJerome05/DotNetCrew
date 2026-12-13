# Design Brief & Information Architecture — Warehouse Inventory Manager (`.NET 10` WinForms)

## 1. Subject Matter & Domain Context
- **Product / Module:** Legacy Warehouse Inventory & Stock Control Desktop Application (upgraded to `.NET 10` WinForms) — primary **Stock Ledger & Quick Adjustment** workspace (`FrmInventoryMain`).
- **Primary User Persona(s):**
  - **Warehouse Receiving / Inventory Clerk (Primary):** High-throughput operator processing 150–400 SKU lookups, bin transfers, cycle-count adjustments, and receiving confirmations per shift on fixed packing-station terminals or mobile cart laptops. Operates 95%+ via keyboard and USB HID barcode scanner (rarely touches a mouse).
  - **Warehouse Shift Supervisor (Secondary):** Audits low-stock alerts, approves variance overrides, and exports shift reconciliation CSVs across dim warehouse bays (benefits heavily from native Dark Mode).
- **Primary Operator Job:** Scan or type a SKU/bin code, verify on-hand vs. reserved availability at a glance, and post a validated stock quantity adjustment or transfer in under 3 seconds without lifting hands from the keyboard.
- **Environment & Constraints:**
  - Dimly lit warehouse aisles and glare-prone packing stations -> **native Windows 11 Dark Mode** (`SystemColorMode.System` default with manual Light/Dark override) and Windows High Contrast support are operational necessities, not cosmetic extras.
  - Mixed monitors (`1080p` @ `100%` packing terminals, `1440p`/`4K` @ `125%–150%` supervisor laptops, `200%` accessibility scaling) -> requires strict `PerMonitorV2` structural containers (`TableLayoutPanel`, `FlowLayoutPanel`, `SplitContainer`) with zero fixed `(X, Y)` coordinate layouts.
  - Legacy WinForms codebase upgraded to `.NET 10` (`net10.0-windows`) -> `*.Designer.cs` must remain untouched during design and strictly CodeDOM-serializable when implemented by `winforms-desktop-agent`.

---

## 2. Target C# / .NET Framework & UI Kit
| Surface | Framework & TFM | Installed UI Kit | Target Theme Modes |
| :--- | :--- | :--- | :--- |
| Desktop | C# WinForms (`.NET 10` / `net10.0-windows`) | Native WinForms controls + generated `AppTheme.cs` & `AppThemeApplicator.cs` (zero third-party skin bloat) | `System` (default), `Light`, `Dark`, `Windows High Contrast` |

---

## 3. Visual Direction & Density Posture
- **Design Language:** **Fluent 2 / Windows 11** — clean flat surface layering (`NeutralBackground1` canvas, `NeutralBackground2` chrome/nav/inspector, `1px` `NeutralStroke2` hairlines), `Segoe UI Variable Text` typography with `Cascadia Code` / `Consolas` tabular numerals for SKU, Bin, On-Hand, Reserved, Available, and Reorder Point columns.
- **Density Posture:** **Compact (Warehouse Default)** with user-switchable **Standard** fallback:
  - Compact controls: `28px` height (`32px` Standard)
  - Compact `DataGridView` rows: `30px` height (`36px` Standard), `32px` column header
  - Container padding: `12px` (`16px` Standard), `8px` sibling control spacing, `12px` section gutter
  - Allows 18–22 visible inventory rows at `1080p` (`100%` DPI) without cramping or sacrificing WCAG legibility.
- **Primary Focal Point (One Bold Choice):** The docked **Quick-Scan & Inline Adjustment Bar** + right-hand **Quick-Adjust Inspector** with a single brand-accented Primary CTA (**`Post adjustment`** / `Ctrl+Enter`). Roughly 90% of the viewport stays calm neutral surfaces so low-stock/out-of-stock status pills and keyboard focus rings read instantaneously.
- **Anti-Slop Check (Explicitly Excluded):**
  - No legacy nested 3D `GroupBox` frames (`BorderStyle.Fixed3D` clutter eliminated in favor of `Body Strong` section headers + `1px` `NeutralStroke2` hairlines).
  - No shadow-heavy "card-kit soup" wrapping every metric or table row.
  - No `ALL-CAPS` tracked eyebrows above headings, decorative gradients, or fake `01 / 02 / 03` badges.
  - No interrupting `MessageBox.Show` popups during validation or routine saves—replaced by non-blocking inline `ErrorProvider` + top semantic danger banner + `StatusStrip` undo/confirmation feedback.
  - No vague `"Submit"` or `"OK"` labels—every action uses concrete warehouse verbs (`Post adjustment`, `Receive PO`, `Clear filters`, `Export CSV`).

---

## 4. Information Architecture & Navigation
```text
[FrmInventoryMain — SplitContainer Navigation Shell]
├── Stock ledger (Default Landing — Alt+1)
│   ├── Quick-Scan / Filter Toolbar (Barcode/SKU input, Warehouse, Status filter, Export CSV)
│   ├── High-Density Inventory DataGridView (VirtualMode-ready, tabular-nums, status badges)
│   └── Collapsible Right Quick-Adjust Inspector (SplitContainer.Panel2: Bin, Qty Delta, Reason, Post)
├── Receiving dock (Alt+2)
│   └── Inbound PO scan & put-away confirmation queue
├── Cycle counts (Alt+3)
│   └── Aisle/Bin blind-count sheets & variance reconciliation
├── Transfers & history (Alt+4)
│   └── Bin-to-bin transfer log & auditable stock adjustment ledger
└── Settings (Footer — Alt+0)
    └── Theme Mode (System / Light / Dark), Density (Compact / Standard), Barcode Prefix & Shortcuts (F1)
```

---

## 5. Low-Fi Structural Wireframe (`FrmInventoryMain`)
```text
+---------------------------------------------------------------------------------------------------+
| [Win11 Title Bar — Native Dark/Light Chrome] Northwind Warehouse Inventory          [_] [□] [X]  |
+------------------+--------------------------------------------------------------------------------+
| Nav Rail (184px) | Stock ledger                                              [+ New SKU (Ctrl+N)] |
| [■] Stock ledger | Warehouse WH-01 North — Live on-hand balances & rapid bin adjustments          |
| [ ] Receiving    |--------------------------------------------------------------------------------|
| [ ] Cycle counts | [ ! Inline Error / Warning Banner — hidden unless active; never steals focus ] |
| [ ] Transfers    |--------------------------------------------------------------------------------|
|                  | Scan / SKU (Ctrl+K)        Warehouse        Status              Actions        |
|                  | [SKU-4410 / Barcode...  ]  [WH-01 North v]  [All statuses v]   [Export CSV]    |
|                  |--------------------------------------------------------------------------------|
|                  | Inventory Grid (DataGridView, 30px compact rows)    | Quick-Adjust Inspector   |
|                  | SKU        Item Name         Bin     OnH  Avail St  | (320px SplitContainer P2)|
|                  | --------------------------------------------------- | SKU-4410                 |
|                  | >SKU-4410  Hex Bolt M10x40  A-04-02  148   120 [OK] | Hex Bolt M10x40 Zinc     |
|                  |  SKU-4418  Pallet Wrap 18"  B-02-01   18    12 [LO] | Bin: A-04-02             |
|                  |  SKU-4425  Thermal Labels   C-01-04    0     0 [OO] | On-Hand: 148 | Avail:120 |
|                  |  SKU-4431  Dock Bumper 12"  D-03-02   42    42 [OR] | ------------------------ |
|                  |  SKU-4440  Nitrile Gloves   A-02-06  310   290 [OK] | Qty delta (+/-) [F2]     |
|                  |  ...                                                | [ -5            ]        |
|                  |                                                     | Reason code              |
|                  |                                                     | [Cycle count adj.     v] |
|                  |                                                     | Reference / PO #         |
|                  |                                                     | [CC-2026-089           ] |
| [ ] Settings     |                                                     | [&Post adjustment] [Esc] |
+------------------+--------------------------------------------------------------------------------+
| StatusStrip: 1,284 SKUs (14 low, 3 out) | Theme: Dark (System) | Ctrl+K Scan · F2 Qty · Ctrl+Ent |
+---------------------------------------------------------------------------------------------------+
```

### Key Conditional & Keyboard Flow Annotations
1. **Barcode Wedge Scan Flow:** Clerk scans barcode into `Scan / SKU` (`Ctrl+K` / `F3`, default startup focus) -> `Enter` matches exact SKU row in `DataGridView`, opens/populates the `320px` right Quick-Adjust Inspector (`SplitContainer.Panel2`), and moves focus straight to `Qty delta` (`F2`).
2. **Rapid Commit & Loopback:** Clerk types `-5` (or `+24`), optionally picks Reason with arrow keys, presses `Ctrl+Enter` (`AcceptButton` when inspector active) -> button enters non-reentrant `"Posting..."` state -> row updates in place -> brief non-blocking `StatusStrip` confirmation (`"Posted -5 on SKU-4410 (Avail: 115) — Ctrl+Z Undo"`) -> focus returns automatically to `Scan / SKU` with text selected for the next scan.
3. **Escape Hierarchy (`CancelButton`):** Pressing `Escape` inside the Inspector clears unsaved delta edits and returns focus to the active grid row; pressing `Escape` from the grid returns focus to `Scan / SKU` (or collapses the inspector on narrow `1024px` terminals).
4. **Window Resize & High-DPI Collapse:** Below `1120px` logical width (or `150%–200%` DPI on `1080p`), the left Nav Rail collapses to `52px` icon-only (`ToolTip` + `AccessibleName` preserved) so the grid and `320px` inspector never clip horizontally.

---

## 6. Two-Pass Originality Critique (Before Building Prototype)
- **What felt generic in Pass 1?**
  - Pass 1 used a standard 4-card KPI dashboard strip across the top (`Total SKUs`, `Low Stock`, `Out of Stock`, `Pending POs`) plus a modal edit dialog when clicking a row. On a `1080p` warehouse monitor at `125%–150%` DPI, KPI cards stole `110px` of vertical height (costing 4 visible ledger rows) and modal popups broke keyboard scan rhythm.
- **What was revised for this specific domain in Pass 2?**
  - **Removed the top KPI card strip** and folded live counts (`1,284 SKUs · 14 low · 3 out`) into clickable status-filter chips / `StatusStrip` telemetry, reclaiming 4 full grid rows.
  - **Replaced modal edit popups** with a docked, keyboard-first `SplitContainer.Panel2` Quick-Adjust Inspector so clerks see full bin/availability context beside the ledger and complete adjustments in 3 keystrokes (`Scan -> Delta -> Ctrl+Enter`) with zero modal flicker.
  - **Elevated `Compact` density (`28px` inputs / `30px` rows) and tabular monospace columns** as the default posture rather than an afterthought, ensuring numeric columns scan vertically without jitter.
