# Screen & Component Specification — Meridian Financial Ledger (Main Shell & Trade Entry)

## 1. Screen Identity & Token Source
- **Product / Module:** Meridian Ledger — Institutional Trade Blotter & Double-Entry Trade Ticket
- **Target Surface & Framework:** Windows Desktop — WPF on `.NET 9` (`net9.0-windows`) using native `ThemeMode` Fluent theme (zero third-party skin dependencies)
- **Screens Covered:** `MainWindow.xaml` (Main Shell) + `Views/TradeEntryView.xaml` (Trade Blotter & Docked Entry Ticket)
- **Single-Source Token File:** [tokens.json](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-1-wpf-net9-fluent-thememode/with_skill/outputs/tokens.json)
- **Generated WPF Theme Dictionaries:**
  - [ThemeTokens.Wpf.Light.xaml](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-1-wpf-net9-fluent-thememode/with_skill/outputs/ThemeTokens.Wpf.Light.xaml)
  - [ThemeTokens.Wpf.Dark.xaml](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-1-wpf-net9-fluent-thememode/with_skill/outputs/ThemeTokens.Wpf.Dark.xaml)
- **Redesigned XAML Templates:**
  - [App.xaml](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-1-wpf-net9-fluent-thememode/with_skill/outputs/App.xaml)
  - [MainWindow.xaml](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-1-wpf-net9-fluent-thememode/with_skill/outputs/MainWindow.xaml)
  - [TradeEntryView.xaml](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-1-wpf-net9-fluent-thememode/with_skill/outputs/TradeEntryView.xaml)
- **Interactive Prototype Canvas:** [trade-entry-canvas.html](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-1-wpf-net9-fluent-thememode/with_skill/outputs/trade-entry-canvas.html)

---

## 2. Design Brief, Visual Direction & Two-Pass Originality Critique

### Domain Grounding
- **Primary Persona:** Treasury operations analyst & settlement desk officer running dual 1440p/4K Windows 11 monitors (`125%–150%` DPI), booking 150–400 fixed-income and FX executions daily via keyboard-first entry.
- **Primary Operator Job:** Enter, validate, and post double-entry trades into the live general ledger blotter while verifying notional exposure, T+1/T+2 settlement dates, and debit/credit balance without leaving the screen.
- **Design Language & Density Posture:** **Fluent 2 / Windows 11 Native** (`ThemeMode="System"`), **Compact Density Default** (`28px` control height, `30px` DataGrid row height, `32px` header height, `12px` container padding, `Segoe UI Variable Text` + `Cascadia Code` / `Typography.NumeralAlignment="Tabular"` for all currency/quantity/price columns).
- **Single Deliberate Focal Point:** The docked right **Trade Entry Ticket Drawer** (`380px`) anchored by a live **Double-Entry Balance Verification Strip** (`Calculated notional (USD)` + `Double-entry balanced · 0.00 variance`) and one high-contrast primary CTA (`Post trade`). Surrounding shell chrome and blotter remain quiet flat neutral layers separated by `1px` semantic hairlines (`ColorNeutralStroke2Brush`).

### Two-Pass Originality & Anti-Slop Critique
- **What felt legacy (2012 WPF) or generic (AI SaaS template) in Pass 1?**
  - Legacy 2012 pitfalls: Nested beveled `GroupBox` frames, blue Aero gradient headers, unlabeled 16x16 bitmap toolbars, modal `MessageBox.Show` error dialogs, and fixed `Margin` layouts clipping at 150% DPI.
  - Modern AI-slop pitfalls avoided: Four identical drop-shadow KPI cards floating above the grid, tracked ALL-CAPS eyebrow labels above every heading, meaningless `01 / 02 / 03` step markers, saturated brand backgrounds across headers, and generic `"Submit"` buttons.
- **What was revised in Pass 2 for institutional financial operations?**
  - Replaced KPI cards with a single quiet hairline `UniformGrid` summary strip (`RadiusOverlay = 8px`, `1px` internal dividers, `tabular-nums` alignment).
  - Docked the Trade Ticket side-by-side (`Grid` + `GridSplitter`, `0px` touching split seam) so operators inspect blotter context while entering tickets without modal popups.
  - Paired every directional (`Buy` / `Sell`) and settlement (`Settled` / `Pending T+1` / `Staged draft`) indicator with both semantic color tokens AND explicit text + symbol glyphs (`▲`, `▼`, `✓`, `◷`, `○`) for colorblind and High Contrast clarity.

---

## 3. Information Architecture & Low-Fi Structural Wireframe

### Navigation Tree
```text
Meridian Ledger (MainWindow.xaml)
├── Trade blotter (Default Landing — TradeEntryView.xaml)
│   ├── Compact Virtualized Blotter Grid (left *)
│   └── Docked Trade Entry Ticket Drawer (right 380px, resizable)
├── Journal ledger
├── Counterparties
├── Settlement queue
├── Reconciliation
└── Ledger settings (ThemeMode: System/Light/Dark, Density: Compact/Standard)
```

### Low-Fi Structural Wireframe
```text
+------------------------------------------------------------------------------------+
| [≡] Meridian Ledger  [Period 2026-Q4 | USD Base]  [Search Ctrl+K] [Compact] [Theme]|
+--------------+-----------------------------------------+---------------------------+
| Nav Rail     | Trade blotter            [Export CSV] [+ New trade ticket]          |
| [|] Blotter  |-----------------------------------------+---------------------------|
|     Journal  | Net USD Exposure | Posted | Pending T+1 | Ledger Variance (0.00)    |
|     C-Party  |-----------------------------------------+---------------------------|
|     Settle   | [Filter input] [Book v] [Side v] [Status v] [Clear]                 |
|     Recon    |-----------------------------------------+---------------------------|
|              | Trade ID | Ticker | Side | C-Party | Qty | Price | Notional | Stat  |
|              | TRD-8841 | UST 10 | ▲Buy | JPM     | 50k | 99.42 | 4,971k   | ✓Set  |
|              | TRD-8840 | EURUSD | ▼Sel | Barcl   | 2.5m| 1.084 | 2,710k   | ◷T+1  |
|              | ... (Virtualized Compact 30px Rows)     |  [Docked Trade Ticket]    |
|              |                                         |  Execution terms          |
|              |                                         |  [Side v] [Book v]        |
|              |                                         |  [Instrument input]       |
|              |                                         |  [Counterparty combo]     |
|              |                                         |  [Qty (mono)] [Price]     |
|              |                                         |  Settlement & GL accounts |
|              |                                         |  [Trade Dt] [Settle Dt]   |
|              |                                         |  [Debit GL account v]     |
|              |                                         |  [Credit GL account v]    |
|              |                                         |  [Calculated Notional]    |
|              |                                         |  [✓ Balanced DR/CR 0.00]  |
|              |                                         |  [Cancel] [Draft] [Post]  |
|--------------|                                         |                           |
| Settings     |                                         |                           |
+--------------+-----------------------------------------+---------------------------+
| Double-entry ledger balanced · 42 executions    Ctrl+K Search | Ctrl+N New | Ctrl+S|
+------------------------------------------------------------------------------------+
```

---

## 4. Layout Geometry, High-DPI & Compact Density Rules

- **Minimum Window Size:** `1024 x 680` (`Width="1360" Height="820"` default).
- **High-DPI & Crisp Rendering:** `UseLayoutRounding="True"`, `SnapsToDevicePixels="True"`, `TextOptions.TextFormattingMode="Ideal"`, `TextOptions.TextRenderingMode="ClearType"`. Tested across `100%`, `125%`, `150%`, and `200%` DPI; Ticket Drawer body sits in an independent `ScrollViewer` so inputs never clip at `200%` DPI while the blotter `DataGrid` remains un-wrapped directly inside its `*` `Grid.Row` to keep `VirtualizingStackPanel` recycling active.
- **Fluent 2 Geometry & Spacing Grid:**
  - `4px` base unit (`8px` between sibling controls and field columns, `12px` between logical form sections and blotter bands, `16px` outer workspace padding).
  - `RadiusControl = 4px` on `TextBox`, `ComboBox`, `Button`, status badges, validation banners.
  - `RadiusOverlay = 8px` on top-level KPI summary container and empty-state panels.
  - `RadiusNone = 0px` on the docked ticket drawer touching the `GridSplitter` seam.
- **Compact vs Standard Density Tokens:**
  - **Compact (Default):** `CompactControlHeight = 28`, `CompactGridRowHeight = 30`, `CompactGridHeaderHeight = 32`, `12px` section spacing.
  - **Standard (User Toggle):** `ControlHeight = 32`, `GridRowHeight = 40`, `GridHeaderHeight = 36`, `16px` section spacing.

---

## 5. `.NET 9` WPF Native Fluent `ThemeMode` & Runtime Switching Architecture

No third-party skin package is needed on `.NET 9`. `App.xaml` sets `ThemeMode="System"`, enabling Windows 11 native Fluent templates (`ApplicationBackgroundBrush`, `TextFillColorPrimaryBrush`, `CardStrokeColorDefaultBrush`) automatically. Semantic brand/financial tokens generated by `Convert-DesignTokens.ps1` (`ThemeTokens.Wpf.Light.xaml` / `ThemeTokens.Wpf.Dark.xaml`) are merged at index `0` and swapped live whenever the user toggles Light, Dark, or System mode.

### Reference `ThemeService` Implementation (for `winforms-desktop-agent` Handoff)
```csharp
using System.Windows;
using Microsoft.Win32;

namespace MeridianLedger.Desktop.Theming;

public sealed class ThemeService
{
    private static readonly Uri LightTokensUri = new("ThemeTokens.Wpf.Light.xaml", UriKind.Relative);
    private static readonly Uri DarkTokensUri  = new("ThemeTokens.Wpf.Dark.xaml", UriKind.Relative);

    public void ApplyThemeMode(ThemeMode mode)
    {
        var app = Application.Current;
        if (app is null) return;

        // 1. Native .NET 9 WPF Fluent ThemeMode switch (System | Light | Dark | None)
        app.ThemeMode = mode;

        // 2. Respect Windows High Contrast without overriding system contrast brushes
        if (SystemParameters.HighContrast)
        {
            return;
        }

        // 3. Synchronize generated semantic token ResourceDictionary at index 0
        bool useDark = mode == ThemeMode.Dark ||
                       (mode == ThemeMode.System && IsWindowsDarkAppsThemeEnabled());

        var targetUri = useDark ? DarkTokensUri : LightTokensUri;
        var merged = app.Resources.MergedDictionaries;
        var nextDict = new ResourceDictionary { Source = targetUri };

        if (merged.Count > 0)
            merged[0] = nextDict;
        else
            merged.Add(nextDict);
    }

    private static bool IsWindowsDarkAppsThemeEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
    }
}
```
> **Critical WPF Rule:** Every view and style MUST reference semantic/Fluent brushes via `{DynamicResource ...}` (never `{StaticResource ...}` for theme colors) so runtime switching updates every open window instantly with zero restart.

---

## 6. Component & Accessibility Mapping (`WPF .NET 9` + Cross-Framework Parity)

| Slot | Semantic Role | WPF `.NET 9` Control & Style | Accessibility & UI Automation Contract | `AutomationProperties.AutomationId` |
| :--- | :--- | :--- | :--- | :--- |
| Theme Switcher | Native Light/Dark/System mode | `ComboBox` (`CompactComboBoxStyle`) + `Label Target` (`_Theme:`) | `AutomationProperties.Name="Application theme mode"`, shortcut `Ctrl+Shift+T` | `shell-theme-selector` |
| Density Toggle | Compact vs Standard grid density | `ToggleButton` (`IsChecked` two-way) | `AutomationProperties.Name="Compact data density"` | `shell-density-toggle` |
| Navigation Rail | Primary module navigation | `ListBox` (`ItemTemplate` with `3px` accent indicator) | `AutomationProperties.Name="Primary ledger modules"`, collapsible via `shell-nav-toggle` | `shell-nav-list` |
| Global Search | Jump to Trade ID / ISIN / GL | `TextBox` (`CompactTextBoxStyle`) | Focused via `Ctrl+K`; tooltip & `AutomationProperties.Name` include shortcut | `shell-global-search` |
| Blotter Grid | Virtualized compact ledger table | `DataGrid` (`CompactLedgerDataGridStyle`, `RowHeight=30`, `VirtualizingPanel.VirtualizationMode=Recycling`) | Right-aligned `Typography.NumeralAlignment="Tabular"` on numeric columns; arrow-key navigation; never inside `ScrollViewer` | `trade-blotter-grid` |
| Directional / Status Pills | Buy/Sell & Settlement state | `Border` + `TextBlock` bound to semantic `ColorTradeBuy*` / `ColorTradeSell*` / `ColorStatus*` brushes | Explicit glyph + text (`▲ Buy`, `▼ Sell`, `✓ Settled`, `◷ Pending T+1`); `1px` border survives High Contrast | *(row template)* |
| Trade Ticket Drawer | Docked right entry form | `Border` (`RadiusNone`) + `ScrollViewer` + `Label Target` mnemonics | Logical `TabIndex` `30–42`, `HeadingLevel="Level2"`, `Validation.ErrorTemplate` + inline helper text | `trade-ticket-drawer` |
| Balance Verification Strip | Live DR/CR & notional readout | `Border` + `Grid` (`Typography.NumeralAlignment="Tabular"`) | `AutomationProperties.LiveSetting="Polite"` announces balance changes to Narrator/NVDA | `ticket-balance-strip` |
| Validation Banner | Non-blocking error feedback | `Border` (`ColorStatusDangerBackgroundBrush` + `1px` `ColorStatusDangerForegroundBrush`) | `AutomationProperties.LiveSetting="Assertive"`; never uses modal `MessageBox.Show` | `ticket-validation-summary` / `blotter-error-banner` |
| Primary CTA | Post validated trade | `Button` (`CompactPrimaryButtonStyle`, `IsDefault="True"`, `MinWidth="116"`) | Shortcut `Ctrl+S`, disables re-entrant clicks during submit, text changes to `"Posting trade..."` | `ticket-post-trade-btn` |

---

## 7. Mandatory 5-State Screen Matrix

| State | Visual Presentation | Copy (Active Voice, Sentence Case) | Focus & Accessibility Behavior |
| :--- | :--- | :--- | :--- |
| **1. Populated** | Compact `30px` alternating zebra rows, right-aligned `tabular-nums` figures, directional Buy/Sell & settlement badges (glyph + text), live ticket drawer populated on row select | Real institutional copy (`UST 4.25 10Y`, `JPMorgan Securities`, `Post trade`) | Logical `TabIndex` across top bar -> nav -> filters -> grid -> ticket; Up/Down keys navigate blotter |
| **2. Loading** | Indeterminate `ProgressBar` (`4px`) + layout-stable blotter placeholder inside grid slot; shell top bar, nav rail, and theme toggle stay responsive | `"Loading ledger blotter..."` | `LiveSetting="Polite"` announces loading state without stealing focus from user |
| **3a. Empty (Zero Data)** | Quiet `ColorNeutralBackground2Brush` framed panel inside grid area with single primary CTA | `"No trades recorded for this period"` + `"Start first trade ticket"` | CTA receives clear `2px` focus ring and moves keyboard focus directly to `TicketInstrumentInput` |
| **3b. Empty (Filter)** | Inline framed empty state distinguishing zero filter hits from an empty ledger | `"No trades match the active filters"` + `"Clear filters"` | Activating `"Clear filters"` resets dropdowns and returns focus to `BlotterFilterInput` |
| **4. Validation / Error** | Non-blocking inline `ColorStatusDangerBackgroundBrush` summary banner + `1px` field error border (`Validation.ErrorTemplate`) + exact recovery text below field + danger balance strip | `"Settlement date (2026-12-10) cannot precede trade date (2026-12-13), and Debit/Credit GL accounts must differ before posting."` | Announced via `LiveSetting="Assertive"`; focus is **never trapped** inside invalid fields so operator can edit any field freely |
| **5. Submitting / Busy** | Primary button disabled (`CanPostTrade = false`), label switches to `"Posting trade..."` while `MinWidth="116"` prevents horizontal layout jump; `Stage draft` disabled; `Cancel` remains available | `"Posting trade..."` | Prevents duplicate ledger postings from double-click or repeated `Ctrl+S`; ViewModel cancels safely via `CancellationToken` on close |

---

## 8. Keyboard Flow, Tab Order & Shortcut Map

- **Sequential `TabIndex` Flow:**
  1. `1` Nav Rail Toggle (`shell-nav-toggle`)
  2. `2` Global Search (`shell-global-search`)
  3. `3` Compact Density Toggle (`shell-density-toggle`)
  4. `4` Theme Mode Selector (`shell-theme-selector`)
  5. `5` Primary Module List (`shell-nav-list`) -> `12` Ledger Settings
  6. `20–21` Blotter Actions (`Export CSV`, `_New trade ticket`)
  7. `22–26` Blotter Filters (`_Filter blotter`, `Book`, `Side`, `Settlement`, `Clear`)
  8. `27` Virtualized Blotter `DataGrid` (`trade-blotter-grid`)
  9. `30–39` Trade Entry Ticket Fields (`_Side` -> `_Book` -> `_Instrument` -> `C_ounterparty` -> `_Quantity` -> `_Price` -> `Trade date` -> `S_ettlement date` -> `_Debit GL account` -> `C_redit GL account`)
  10. `40–42` Ticket Actions (`_Post trade` -> `Stage _draft` -> `_Cancel`)
- **Window `InputBindings` & Accelerators:**
  - `Ctrl+K`: Focus global search (`GlobalSearchBox`)
  - `Ctrl+N`: Reset and focus new trade ticket (`TicketInstrumentInput`)
  - `Ctrl+S` / `Enter` (`IsDefault="True"`): Post validated trade
  - `Ctrl+Shift+T`: Cycle native WPF `ThemeMode` (`System` -> `Light` -> `Dark`)
  - `Escape` (`IsCancel="True"`): Cancel unsaved edit or reset ticket and return focus to selected blotter row
  - `Alt` Mnemonics: `_Theme`, `_New trade ticket`, `_Filter blotter`, `_Side`, `_Book`, `_Instrument`, `C_ounterparty`, `_Quantity`, `_Price`, `S_ettlement date`, `_Debit GL account`, `C_redit GL account`, `Stage _draft`, `_Cancel`

---

## 9. Jakob Nielsen's 10 Usability Heuristics Audit

| # | Heuristic | Audit Finding & Design Mitigation | Severity |
| :-: | :--- | :--- | :-: |
| 1 | Visibility of system status | Live Double-Entry Balance Strip updates notional & DR/CR balance as operator types; bottom status bar announces ledger balance health; `"Posting trade..."` communicates in-flight commit. | `0` |
| 2 | Match between system & real world | Uses authentic treasury terminology (`Trade blotter`, `Notional (USD)`, `Pending T+1`, `Debit/Credit GL account`, `Stage draft`, `Post trade`)—no internal DB column names. | `0` |
| 3 | User control & freedom | Non-destructive `Stage draft` and `Cancel (Esc)` restore clean state; focus is never trapped on invalid fields; theme & density preferences switch live without restart. | `0` |
| 4 | Consistency & standards | Strict Fluent 2 Windows 11 conventions (`ThemeMode`, `4px`/`8px` radii, sentence case, consistent verb `"Post trade"` across CTA, tooltip, and status confirmation). | `0` |
| 5 | Error prevention | Live DR == CR account check and Settlement Date >= Trade Date validation block unbalanced posting before commit; disabled button prevents duplicate execution on double-click. | `0` |
| 6 | Recognition rather than recall | Active filters, GL account numbers + names (`1100 — Trading Securities Inventory`), selected blotter row context, and footer shortcut legend stay visible on screen. | `0` |
| 7 | Flexibility & efficiency of use | Full keyboard-only booking loop (`Ctrl+N` -> Tab through fields -> `Ctrl+S`), `Alt` mnemonics on every input, resizable `GridSplitter`, and Compact (`30px`) vs Standard (`40px`) density toggle. | `0` |
| 8 | Aesthetic & minimalist design | Eliminated 2012 beveled `GroupBox` clutter and shadow-heavy card grids; flat neutral layering with `1px` semantic hairlines keeps focus on numeric blotter data and the balance strip. | `0` |
| 9 | Recognize, diagnose & recover from errors | Inline `ColorStatusDanger*` summary banner + field-level message name the exact rule and values (*"Settlement date (2026-12-10) cannot precede trade date (2026-12-13)"*) with one-click `Retry` on load faults. | `0` |
| 10 | Help & documentation | Field-level `AutomationProperties.HelpText` examples (`UST 4.25 10Y`), tooltips showing keyboard shortcuts, and persistent status-bar shortcut cheat strip. | `0` |

**Audit Outcome:** **0 Severity 3–4 issues**, **0 Severity 1–2 unresolved issues** — Cleared for engineering implementation.

---

## 10. Engineering Handoff Contract (`winforms-desktop-agent` & `qa-testing-agent`)
- **To `winforms-desktop-agent` (Pod 04):**
  - Integrate `tokens.json`, generated `ThemeTokens.Wpf.Light.xaml` & `ThemeTokens.Wpf.Dark.xaml`, `App.xaml`, `MainWindow.xaml`, and `TradeEntryView.xaml` into the `.NET 9` WPF project (`<TargetFramework>net9.0-windows</TargetFramework>`, `<UseWPF>true</UseWPF>`).
  - Implement `ThemeService` (Section 5) and wire `CommunityToolkit.Mvvm` (`ObservableValidator` + `INotifyDataErrorInfo` + `[RelayCommand(IncludeCancelCommand = true)]`) for `TradeEntryViewModel` and `MainWindowViewModel`.
  - Preserve `VirtualizingPanel.IsVirtualizing="True"` on `TradesDataGrid` and ensure all static brushes/converters avoid UI-thread allocations.
- **To `qa-testing-agent` (Pod 08):**
  - Bind FlaUI desktop UI automation smoke tests to the stable `AutomationProperties.AutomationId` hooks defined in Section 6 (`shell-theme-selector`, `shell-density-toggle`, `trade-blotter-grid`, `ticket-instrument-input`, `ticket-balance-strip`, `ticket-post-trade-btn`).
  - Verify High Contrast mode (`SystemParameters.HighContrast == true`), 150%/200% DPI scaling, and keyboard-only trade entry (`Ctrl+N` -> `Ctrl+S`).
