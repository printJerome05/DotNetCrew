# .NET 9 WPF Financial Ledger Redesign Specification

## 1. Redesign Goals & Modernization Strategy
Legacy 2012-era WPF financial desktop apps typically suffer from Aero/Classic chrome, harsh grey borders, oversized dialog-driven trade forms, poor numeric scannability, zero dark-mode support, and minimal screen-reader/keyboard ergonomics.

This redesign modernizes the application onto **native .NET 9 WPF Fluent theming** without introducing heavy third-party UI suites, delivering:
- **Native .NET 9 Fluent Theme (`ThemeMode`)**: Declarative `ThemeMode="System"` in `App.xaml` with live runtime switching (`System`, `Light`, `Dark`) and Windows High Contrast compliance.
- **Institutional Compact Data Density**: Tight 28 px blotter rows, 28 px form inputs, tabular lining numerals (`Typography.NumeralAlignment="Tabular"`), and a runtime toggle between `Compact` and `Standard` density.
- **Side-by-Side Workspace Efficiency**: A collapsible Windows 11 navigation rail, compact KPI strip, virtualized ledger blotter `DataGrid`, and a resizable docked **Trade Entry Ticket** (`F2` / `Ctrl+N`) so operators can book trades without losing sight of live ledger entries.
- **WCAG 2.1 AA + UI Automation Accessibility**: High-contrast semantic tokens (>= 4.5:1 text contrast), dual-encoded financial states (color + symbol + text), explicit `Label.Target` + `AutomationProperties.LabeledBy`, live-region announcements (`Polite` / `Assertive`), and full keyboard navigation.

---

## 2. Native .NET 9 Fluent Theme & Light/Dark Architecture

### 2.1 Enabling Native Fluent in .NET 9
- **Project (`FinancialLedger.csproj`)**: Targets `net9.0-windows10.0.19041.0` with `<UseWPF>true</UseWPF>`, `<ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>`, and `<NoWarn>$(NoWarn);WPF0001</NoWarn>` (suppressing the .NET 9 experimental warning on `ThemeMode`).
- **Application (`App.xaml`)**: Sets `ThemeMode="System"` directly on `<Application>` so all built-in controls (`TextBox`, `ComboBox`, `DatePicker`, `Button`, `ScrollViewer`, `Window`) inherit native Windows 11 Fluent geometry, hover/pressed states, and dark/light palettes automatically.

### 2.2 Synchronized Semantic Token Layer
While .NET 9's Fluent theme handles standard controls, financial ledgers require domain-specific tokens (Buy/Long, Sell/Short, Positive/Negative P&L, Pending/Flagged settlement states, and elevated card surfaces).
- **`ThemeService.cs`** coordinates:
  1. Updating `Application.Current.ThemeMode` (`ThemeMode.System`, `ThemeMode.Light`, `ThemeMode.Dark`).
  2. Resolving the effective Windows theme via `HKCU\...\Personalize\AppsUseLightTheme` when `System` is active, and subscribing to `SystemEvents.UserPreferenceChanged` for instant OS theme tracking.
  3. Swapping the active `SemanticTokens.*.xaml` merged dictionary (`Light`, `Dark`, or `HighContrast`) so all `{DynamicResource}` brushes repaint immediately without restarting windows.
  4. Listening to `SystemParameters.StaticPropertyChanged` for `HighContrast`: when OS High Contrast is active, custom colors step aside and bind directly to `SystemColors.*ColorKey`.

### 2.3 Color & Contrast Summary
| Semantic Role | Light Token | Dark Token | Non-Color Cue |
| :--- | :--- | :--- | :--- |
| Primary Text on Surface | `#171C26` on `#FFFFFF` (17.1:1) | `#F3F6FA` on `#242933` (13.4:1) | Typography weight & hierarchy |
| Secondary Text on Surface | `#4F5B6E` on `#FFFFFF` (6.8:1) | `#B6C0D0` on `#242933` (8.1:1) | Reduced font size |
| Buy / Positive P&L | `#0C663F` on `#E6F5EE` (6.4:1) | `#5BE0A5` on `#17382B` (7.9:1) | `▲ BUY` / `+` prefix |
| Sell / Negative P&L / Error | `#B42318` on `#FDECEB` (5.6:1) | `#FF8A80` on `#421E22` (6.3:1) | `▼ SELL` / `-` prefix |
| Pending / Warning | `#8A4B00` on `#FEF4E5` (6.1:1) | `#F5C35B` on `#3F3116` (7.7:1) | `◷ Pending` icon + label |
| Keyboard Focus Ring | `#005FB8` (2 px outer outline) | `#60CDFF` (2 px outer outline) | 2 px rounded focus adorner |

---

## 3. Compact Data Density System
Defined in `Themes/CompactDensity.xaml` and toggled dynamically via `ThemeService.SetDensity(...)`:

| Metric Resource Key | Compact Mode (Default) | Standard Mode | Purpose |
| :--- | :---: | :---: | :--- |
| `LedgerRowHeight` | `28 px` | `36 px` | Fits ~20–25 blotter rows above the fold at 1080p |
| `LedgerHeaderHeight` | `30 px` | `38 px` | Compact, scannable column headers |
| `LedgerCellPadding` | `8, 2, 8, 2` | `12, 6, 12, 6` | Clean horizontal breathing room, tight vertical cadence |
| `CompactInputHeight` | `28 px` | `34 px` | High-density trade ticket fields without clipping descenders |
| `LedgerFontSize` | `12 px` | `13.5 px` | Sharp `Segoe UI Variable Text` legibility at 100–200% DPI |

**Numeric Precision Rules**:
- All prices, quantities, notional totals, P&L values, and timestamps use `Typography.NumeralAlignment="Tabular"` and `Typography.NumeralStyle="Lining"`, right-aligned with matching column header alignment.
- Trade IDs use `Cascadia Mono` / `Consolas` for instant character distinction (`0` vs `O`, `1` vs `I`).
- The blotter `DataGrid` enforces `EnableRowVirtualization="True"`, `VirtualizationMode="Recycling"`, and `ScrollViewer.CanContentScroll="True"` to sustain 60 fps scrolling across tens of thousands of ledger rows.

---

## 4. Layout Blueprints

### 4.1 Main Shell (`Views/MainWindow.xaml`)
```
+--------------+--------------------------------------------------------------+
| Nav Rail     | Top Command Bar: [Book v] [Search Ctrl+K] [Theme] [Density]  |
| (204 / 56px) |                              [Ticket F2] [+ New Trade]       |
|              +---------------------------------------+---+------------------+
| [≡] APEX     | KPI Strip (4 compact tabular cards)   |   | Trade Entry      |
|              +---------------------------------------+   | Ticket (388px)   |
| • Ledger     |                                       | S |                  |
| • Positions  |  Financial Ledger Blotter (DataGrid)  | P | [▲ Buy | ▼ Sell] |
| • Settle     |  - Virtualized compact rows (28px)    | L | Instrument/Type  |
| • Audit      |  - Tabular right-aligned numerics     | I | Qty / Price /CCY |
|              |  - Icon+Text Side & Status indicators | T | Account / Cpty   |
| [● FIX Live] |                                       |   | Pre-Trade Impact |
|              |                                       |   | [Book Ctrl+Enter]|
+--------------+---------------------------------------+---+------------------+
| Status Bar (Polite live region)     Shortcuts: Ctrl+N • Ctrl+Enter • Alt+T  |
+-----------------------------------------------------------------------------+
```

### 4.2 Trade Entry Screen (`Views/TradeEntryView.xaml`)
- **Zero-Modal Docked Ticket**: Embedded directly in the shell via a resizable `GridSplitter` (`F2` collapses/expands) so traders verify blotter positions while entering tickets.
- **Structured Multi-Column Compact Grid**:
  1. Segmented **Buy / Sell** toggle with strong semantic border, tint, directional symbol (`▲` / `▼`), and mnemonics (`Alt+B`, `Alt+S`).
  2. **Instrument & Order Type** (2-column row, uppercase ticker formatting).
  3. **Quantity, Price & Currency** (3-column row, right-aligned tabular numeric inputs).
  4. **Account / Book & Counterparty** (2-column row).
  5. **Settlement Date** (`DatePicker`, default T+1) and **Audit Notes**.
  6. **Pre-Trade Ledger Impact Card**: Real-time Gross Notional, Estimated Fees (1.5 bps), and Net Settlement Amount wrapped in `AutomationProperties.LiveSetting="Polite"`.
  7. **Sticky Footer**: Primary CTA updates dynamically (`Book Buy Trade` / `Book Sell Trade`), paired with `Stage Draft` and `Reset (Esc)`.

---

## 5. Accessibility & Keyboard Choreography

### 5.1 Keyboard Map
| Shortcut | Scope | Action |
| :--- | :--- | :--- |
| `Ctrl + N` | Shell | Opens Trade Entry drawer and resets ticket for a new booking |
| `F2` | Shell | Toggles Trade Entry drawer open/collapsed |
| `Ctrl + K` | Shell | Focuses and selects text in the global ledger search bar |
| `Alt + T` | Shell | Cycles Fluent `ThemeMode` (`System` → `Light` → `Dark`) |
| `Ctrl + Enter` | Trade Entry | Validates and books the active trade to the ledger |
| `Esc` | Trade Entry | Clears form inputs and validation errors |
| `Alt + B / S / I / Q / P` | Trade Entry | Direct mnemonic focus jump to Buy, Sell, Instrument, Quantity, Price |

### 5.2 Screen Reader & UI Automation Guarantees
- **Landmarks & Headings**: Primary regions declare `AutomationProperties.Name`, and section titles set `AutomationProperties.HeadingLevel` (`Level1` for Blotter, `Level2` for Trade Entry Ticket).
- **Label Association**: Every input field uses `<Label Target="{Binding ElementName=...}" />` paired with `AutomationProperties.LabeledBy` and contextual `AutomationProperties.HelpText`.
- **Live Regions**:
  - Validation error banners and inline `Validation.ErrorTemplate` messages use `AutomationProperties.LiveSetting="Assertive"`.
  - Pre-trade calculation totals, confirmation banners, and shell status bar announcements use `AutomationProperties.LiveSetting="Polite"`.
- **Focus Visibility**: Every interactive control uses `LedgerFocusVisualStyle` (2 px high-contrast rounded outline) so keyboard focus is unmistakable in Light, Dark, and High Contrast modes.
