# Screen & Component Specification — Meridian Branch Operations Suite (Blazor Web App + Avalonia UI Kiosk)

## 1. Design Brief & Suite Identity
- **Suite Name:** Meridian Branch Operations Suite
- **Design Language:** **Fluent 2 / Windows 11** (single semantic token source projected onto Web CSS variables and Avalonia `ResourceDictionary`)
- **Single Source of Truth:** [tokens.json](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-2-blazor-avalonia-unified-tokens/with_skill/outputs/tokens.json)
- **Generated Theme Artifacts:**
  - Web (ASP.NET Core 9 Blazor): [tokens.css](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-2-blazor-avalonia-unified-tokens/with_skill/outputs/tokens.css)
  - Desktop (.NET 10 Avalonia UI): [ThemeTokens.Avalonia.axaml](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-2-blazor-avalonia-unified-tokens/with_skill/outputs/ThemeTokens.Avalonia.axaml) + [App.axaml](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-2-blazor-avalonia-unified-tokens/with_skill/outputs/App.axaml)
- **Interactive Dual-Surface Prototype:** [branch-suite-canvas.html](file:///c:/Users/Jerome/.agents/skills/DotNetCrew/ui-designer-agent-workspace/iteration-1/eval-2-blazor-avalonia-unified-tokens/with_skill/outputs/branch-suite-canvas.html)

| Surface | Target Framework & TFM | Recommended UI Kit | Density Posture | Theme Modes |
| :--- | :--- | :--- | :--- | :--- |
| **Back-Office Manager Portal** | ASP.NET Core 9 Blazor Web App (`net9.0`, Interactive Auto/Server + Static SSR shell) | **Fluent UI Blazor v5** (`Microsoft.FluentUI.AspNetCore.Components`) + `tokens.css` | `Standard` default (`32px` control / `40px` row), user-toggleable `Compact` | Light / Dark / High Contrast (`forced-colors`) |
| **Branch Counter Kiosk** | .NET 10 Avalonia UI (`net10.0`, Windows 11 + Linux Wayland/X11) | Built-in Avalonia **`FluentTheme`** (`DensityStyle="Compact"`) + `ColorPaletteResources` + `Avalonia.Controls.DataGrid` | `Compact` default (`28px` control / `32px` row); `Normal` variant for touch-only kiosks | Light / Dark (`RequestedThemeVariant="Default"`) + High-Contrast token parity |

---

## 2. Blazor Component Library Recommendation (Fluent 2 Alignment)

### Recommended Choice: **Fluent UI Blazor v5 (`Microsoft.FluentUI.AspNetCore.Components`)**

For a unified C# suite pairing an ASP.NET Core 9 Blazor Web App with a `.NET 10` Avalonia UI `FluentTheme` desktop client, **Fluent UI Blazor v5** is the strongest choice—never mix two competing Blazor component suites in the same app:

| Criterion | **Fluent UI Blazor v5** *(Recommended)* | MudBlazor | Radzen.Blazor | Bootstrap 5 / Tailwind + QuickGrid |
| :--- | :--- | :--- | :--- | :--- |
| **Visual Parity with Avalonia `FluentTheme`** | **Native Fluent 2** — identical 4px/8px corner radii, neutral surface layering, focus rings, typography ramp, and subtle strokes | Material Design 3 — requires heavy overrides to stop looking like Material next to Avalonia Fluent | Has a `fluent` stylesheet, but spacing, shadows, and icon grammar still diverge from Fluent 2 | Full control, but forces engineering to build drawers, dialogs, message bars, and comboboxes from scratch |
| **Theming & Token Model** | W3C Web Components + native CSS Design Tokens (`--color-neutral-background-1`, `--control-corner-radius`, etc.) bridged cleanly from `tokens.css` | C# `MudTheme` object (`PaletteLight`/`PaletteDark`) — clean C# DX, but Material-shaped elevation & ripple | Pre-compiled CSS + `--rz-*` CSS custom property overrides | Direct `tokens.css` variables + `.razor.css` isolation |
| **Accessibility & Runtime Efficiency** | **WCAG 2.2 AA** out-of-the-box via Fluent Web Components; low Blazor circuit CPU overhead; native keyboard nav | Good accessibility; heavier C# render-tree diffing on dense grids | Strong CRUD `RadzenDataGrid`; heavier JS/CSS bundle | Tiny Static SSR footprint, but ARIA/keyboard traps must be hand-engineered |
| **Best Fit** | **Paired Desktop + Web .NET suites targeting Fluent 2** | C#-first teams preferring Material aesthetics | Data-grid-heavy standalone CRUD portals | Public editorial sites or strict bespoke marketing brands |

### Bridging `tokens.css` into Fluent UI Blazor v5 (`App.razor` / `MainLayout.razor`)
Load `tokens.css` after the Fluent UI base stylesheet and map our generated semantic custom properties cleanly so both light, dark, and high-contrast modes stay locked to `tokens.json`:

```razor
@* App.razor <head> *@
<link rel="stylesheet" href="_content/Microsoft.FluentUI.AspNetCore.Components/css/reboot.css" />
<link rel="stylesheet" href="css/tokens.css" />
<link rel="stylesheet" href="css/fluent-bridge.css" />

@* MainLayout.razor *@
<FluentDesignTheme @bind-Mode="@_themeMode" StorageName="meridian-theme" />
```

```css
/* wwwroot/css/fluent-bridge.css — bridges tokens.css into Fluent UI Blazor v5 tokens */
:root {
  --neutral-layer-1: var(--color-neutral-background-1);
  --neutral-layer-2: var(--color-neutral-background-2);
  --neutral-layer-3: var(--color-neutral-background-3);
  --neutral-foreground-rest: var(--color-neutral-foreground-1);
  --accent-fill-rest: var(--color-brand-background);
  --accent-fill-hover: var(--color-brand-background-hover);
  --accent-fill-active: var(--color-brand-background-pressed);
  --focus-stroke-outer: var(--color-stroke-focus-2);
  --control-corner-radius: 4;
  --layer-corner-radius: 8;
  --body-font: var(--font-family-base);
}
```

---

## 3. Information Architecture & Low-Fi Structural Wireframes

### Shared Information Architecture
```text
Meridian Branch Operations Suite
├── Dispatch Queue (Default Landing — Back-Office & Kiosk)
│   ├── Live Queue Grid + Inline Filter Bar
│   └── 380px–420px Slide-Over Inspector Drawer (Release / Hold / Override)
├── Kiosk Terminals (Back-Office Manager: fleet health, OS/DPI diagnostics, offline queue depth)
├── Shift Reconciliation (Cash/ledger totals, variance approval, CSV export)
└── Theme & Settings (System/Light/Dark/High-Contrast, Standard/Compact density, Shortcuts)
```

### Low-Fi Structural Wireframe (Shared Across Blazor & Avalonia)
```text
+----------------------------------------------------------------------------------+
| [Avalonia: OS Titlebar + Online Sync Pill] | [Blazor: Meridian Topbar + User]    |
+---------------+------------------------------------------------------------------+
| Nav Rail      | Page Title (Title 28/36)                    [Release pickup CTA] |
| [|] Dispatch  | Concise domain subtitle (Body 14/20, Foreground2)                |
|     Kiosks    |------------------------------------------------------------------|
|     Reconcile | Quiet Metric Strip (Ready: 18 | Holds: 3 | Value: 24,615.40)     |
|     Settings  |------------------------------------------------------------------|
|               | [Barcode/Search] [Branch v] [Status v] [Inspector] [Export CSV]  |
|               |------------------------------------------------------------------|
|               | DataGrid / FluentDataGrid           | Slide-Over Detail Pane     |
|               | Dispatch# | Branch | Status | Total | DSP-8842 (380px–420px)     |
|               | DSP-8842  | BR-04  | Hold   | 1,420 | Override note input        |
|               | DSP-8841  | BR-01  | Ready  |   685 | [Hold] [Approve & release] |
+---------------+------------------------------------------------------------------+
| Status Bar: 4 dispatches shown | Ctrl+K Search · F2 Scan · Ctrl+Enter · Esc      |
+----------------------------------------------------------------------------------+
```

---

## 4. Layout Geometry, Breakpoints, Linux/Windows DPI & Materials

- **4px Fluent 2 Spacing Grid:** `8px` between sibling controls and header-to-control; `12px` between distinct groups and compact container padding; `16px–24px` outer workspace padding.
- **Corner Radii:** `ControlCornerRadius = 4px` (buttons, inputs, badges, nav items); `OverlayCornerRadius = 8px` (drawers, dialogs, table frames); `0px` on touching split edges or maximized Linux kiosk displays.
- **Typography & Cross-Platform Font Parity:**
  - **Windows 11:** `Segoe UI Variable` (`Cascadia Code` for tabular IDs/currency).
  - **Linux Branch Kiosks (Ubuntu / Debian / Fedora):** Explicit fallback chain `Segoe UI Variable Text, Inter, Noto Sans, Ubuntu, sans-serif` (and `JetBrains Mono` / `DejaVu Sans Mono`), bundled via `avares://` font assets if offline kiosk images omit Inter/Noto.
  - Strict Fluent 2 ramp (`12/16`, `14/20`, `18/24`, `20/28`, `28/36`, `40/52`, `68/92`) with `tabular-nums` / right-aligned monospaced numbers on all currency, item counts, and dispatch IDs.
- **Materials & Linux Fallback Restraint:**
  - On Windows 11 Avalonia kiosks, `Window.TransparencyLevelHint="Mica, AcrylicBlur, None"` gives native Mica on the base window chrome with automatic solid fallback (`ColorNeutralBackground2Brush`) on focus loss.
  - On Linux Wayland/X11 kiosks, avoid forcing translucent compositor hacks; render the clean solid `ColorNeutralBackground2Brush` chrome with `1px` `ColorNeutralStroke2Brush` hairlines so kiosk readability is crisp under harsh retail lighting.
- **Responsive / DPI Breakpoints:**
  - **Avalonia Kiosk:** Minimum `1024x680` DIPs; verified at `100%`, `125%`, `150%`, and `200%` DPI scale factors using vector DIPs and flat `Grid` star rows (never nest `DataGrid` inside an outer `ScrollViewer`).
  - **Blazor Web App:**
    - `>= 1280px` (`Desktop`): `232px` expanded `FluentNavMenu` + full columns + inline `380px–420px` right inspector panel.
    - `768px–1279px` (`Tablet`): `60px` collapsed icon rail + slide-over overlay drawer.
    - `<= 767px` (`Mobile`): Horizontal scrollable/off-canvas nav + single-column responsive view with zero horizontal page scroll.

---

## 5. Cross-Framework Component Mapping (Blazor Fluent v5 <-> Avalonia UI .NET 10)

| UI Slot | Semantic Role | ASP.NET Core 9 Blazor (`Fluent UI Blazor v5`) | `.NET 10` Avalonia UI (`FluentTheme`) | Test & Accessibility Hook (`data-testid` / `AutomationId`) |
| :--- | :--- | :--- | :--- | :--- |
| **App Navigation Shell** | Primary module switcher | `<FluentLayout>` + `<FluentNavMenu Width="232" Collapsible="true">` | `<SplitView IsPaneOpen="True" DisplayMode="CompactInline" OpenPaneLength="232">` + `<ListBox>` | `primary-nav` |
| **Primary CTA Button** | Release selected pickup | `<FluentButton Appearance="Appearance.Accent">` | `<Button Classes="primary">` | `release-dispatch-btn` |
| **Secondary Action** | Export CSV / Toggle inspector | `<FluentButton Appearance="Appearance.Outline">` | `<Button Classes="subtle">` | `export-csv-btn` |
| **Destructive / Hold CTA** | Place pickup on hold | `<FluentButton Appearance="Appearance.Outline" Class="btn-danger">` | `<Button Classes="danger">` | `hold-pickup-btn` |
| **Barcode / Search Box** | Scan or search dispatch | `<FluentSearch Placeholder="Scan or type DSP-8842" Immediate="true" />` | `<TextBox Watermark="Scan or type DSP-8842" />` | `dispatch-search-input` |
| **Filter Dropdowns** | Branch & Status filter | `<FluentSelect TOption="string" />` | `<ComboBox />` | `branch-filter-select` / `status-filter-select` |
| **Main Queue Grid** | High-density sortable table | `<FluentDataGrid TGridItem="DispatchRow" Virtualize="true" GridTemplateColumns="..." />` | `<DataGrid ItemsSource="{Binding Dispatches}" IsReadOnly="True" CanUserSortColumns="True" />` | `dispatch-grid` |
| **Status Badge** | Icon + label status pill | `<FluentBadge Appearance="Appearance.Neutral" Class="badge-...">` | `<Border Classes="status-badge">` + icon + `<TextBlock>` | `dispatch-status-badge` |
| **Slide-Over Detail Pane** | Inspector / override form | `<FluentDialog Type="DialogType.Panel" Alignment="HorizontalAlignment.Right">` (or docked right `<aside>`) | `<SplitView PanePlacement="Right" OpenPaneLength="380">` | `dispatch-detail-drawer` |
| **Validation / Error Bar** | Actionable error alert | `<FluentMessageBar Intent="MessageIntent.Error" role="alert">` | `<Border Classes="info-bar-danger">` + `<TextBlock>` + `DataValidationErrors` | `validation-summary` |
| **Loading State** | Non-blocking skeleton | `<FluentSkeleton Shimmer="true" />` (`aria-busy="true"`) | `<ProgressBar IsIndeterminate="True" />` + skeleton placeholders | `queue-loading-skeleton` |
| **Confirmation Dialog** | Manager PIN / override | `<FluentDialog Modal="true">` | Modal `<Window>` (`ShowDialog(owner)`) | `override-confirm-dialog` |

### Avalonia Design-Time Previewer Contract (`Design.DataContext`)
Every Avalonia view MUST attach a static design-time ViewModel so Visual Studio, VS Code, and JetBrains Rider render realistic populated queue rows without live network/SQLite calls:

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:vm="using:Meridian.BranchOps.Kiosk.ViewModels"
             x:Class="Meridian.BranchOps.Kiosk.Views.DispatchQueueView"
             x:DataType="vm:DispatchQueueViewModel"
             Design.DataContext="{x:Static vm:DesignDispatchQueueViewModel.Instance}">
    <Grid RowDefinitions="Auto,Auto,*,Auto" RowSpacing="{StaticResource SpacingM}">
        <!-- Virtualized DataGrid lives in '*' row — never inside an outer ScrollViewer -->
        <DataGrid Grid.Row="2"
                  AutomationProperties.AutomationId="dispatch-grid"
                  ItemsSource="{Binding Dispatches}"
                  SelectedItem="{Binding SelectedDispatch}" />
    </Grid>
</UserControl>
```

---

## 6. Mandatory 5-State Screen Matrix

| State | Visual Presentation | Domain Copy (Active Voice, Sentence Case) | Focus & Accessibility Behavior |
| :--- | :--- | :--- | :--- |
| **1. Populated** | Flat `1px` bordered grid (`RadiusOverlay = 8px`), right-aligned `tabular-nums` currency/IDs, status badges combining symbol + label + semantic fill/border | `"Branch dispatch queue"` / `"Counter pickup queue"`, `"Release selected pickup"` | Arrow keys navigate rows; `Enter` opens inspector drawer; selected row uses `ColorNeutralBackgroundSelected` |
| **2. Loading** | Layout-stable 3-row skeleton table (Blazor) or indeterminate top `ProgressBar` + placeholder rows (Avalonia); header and nav stay interactive | `"Loading branch dispatches..."` | `aria-busy="true"` on Blazor container; zero layout height jump when rows hydrate |
| **3a. Empty (Zero Data)** | Quiet dashed container (`ColorNeutralBackground2`) with single primary action | `"No branch dispatches in this shift"` / `"Scan a pick ticket barcode or create a counter pickup to open the shift queue."` / CTA: `"Create counter pickup"` | Primary CTA receives clear focus ring (`ColorStrokeFocus2`) |
| **3b. Empty (Filter)** | Inline empty state echoing active filter criteria + one-click reset | `"No dispatches match 'BR-04-LNX + Exception hold'"` / CTA: `"Clear filters"` | Activating `"Clear filters"` returns focus directly to `dispatch-search-input` |
| **4. Validation / Error** | Top `FluentMessageBar` (`Error`) / `Border.info-bar-danger` + inline field validation text explaining *what failed* and *how to fix* | `"Hold DSP-8842 requires manager override PIN because variance exceeds $250.00. Enter an override reason in the detail panel before releasing."` | Announced via `role="alert"` / `LiveSetting="Assertive"`; never traps keyboard focus |
| **5. Submitting / Busy** | Disable primary CTA while preserving width + explicit progress verb; keep form inputs intact on transient failure | `"Releasing pickup..."` | Prevents duplicate submissions; `CancellationToken` cancels gracefully on window/drawer close |

---

## 7. Keyboard Flow & Shortcut Map

- **Logical Tab Order:** `1. Skip-to-content / Nav Rail` -> `2. Barcode/Search Input` -> `3. Branch Filter` -> `4. Status Filter` -> `5. Primary CTA` -> `6. Dispatch Grid` -> `7. Inspector Fields` -> `8. Hold / Approve & Release`
- **Unified Shortcuts (Blazor + Avalonia `KeyBindings`):**
  - `Ctrl+K`: Focus barcode/search input
  - `F2`: Arm barcode scanner input on Avalonia branch kiosks
  - `Ctrl+Enter`: Approve & release selected dispatch (when inspector is valid)
  - `Escape`: Close inspector drawer or cancel confirmation dialog, restoring focus to the triggering grid row
  - `Alt+R` / `Alt+H`: Desktop mnemonics (`_Release pickup`, `_Hold pickup`)

---

## 8. Jakob Nielsen's 10 Usability Heuristics Audit

| # | Heuristic | Design Verification | Severity |
| :--- | :--- | :--- | :---: |
| 1 | Visibility of System Status | Persistent online/offline sync pill (`Online · Sync 2s ago`), submitting verb (`"Releasing pickup..."`), and `Queued sync` badge for offline Linux kiosks | `0` |
| 2 | Match Between System & Real World | Uses branch vocabulary (`"Counter pickup queue"`, `"Exception hold"`, `"Release selected pickup"`) instead of DB columns (`IsReleasedFlag`, `TenantId`) | `0` |
| 3 | User Control & Freedom | `Escape` closes inspector cleanly; `"Clear filters"` resets empty search hits; non-destructive `"Hold pickup"` avoids silent deletes | `0` |
| 4 | Consistency & Standards | Identical verbs, semantic colors, radii (`4px`/`8px`), and shortcut hints across Blazor Web App and Avalonia Linux/Windows kiosks | `0` |
| 5 | Error Prevention | Constrained branch/status dropdowns, explicit variance threshold messaging (`$250.00` override rule), disabled button during submission | `0` |
| 6 | Recognition Rather Than Recall | Active filter terms echoed in empty-filter state; shortcut legend anchored in footer status bar; selected row metadata stays visible in inspector | `0` |
| 7 | Flexibility & Efficiency of Use | Compact density + `F2` barcode shortcut for high-throughput kiosk operators; Standard density + responsive breakpoints for regional web managers | `0` |
| 8 | Aesthetic & Minimalist Design | Quiet single-row metric strip and flat surface layering (`Background1` / `Background2`) replace shadow-heavy card grids; brand blue reserved strictly for primary CTA, active rail bar, and focus ring | `0` |
| 9 | Help Users Recognize, Diagnose & Recover from Errors | Plain-language banner states exact dispatch ID (`DSP-8842`), business rule (`> $250.00`), and exact recovery action | `0` |
| 10 | Help & Documentation | Inline override-note helper labels, contextual tooltips, and persistent footer shortcut strip eliminate external manual lookups | `0` |

**Result:** **0 Severity 3–4 issues** (all 10 heuristics pass at Severity `0`).

---

## 9. Anti-Slop Two-Pass Quality Critique
- **Pass 1 Critique:** Avoided wrapping KPI numbers in 4 floating drop-shadow SaaS cards, avoided decorative gradient headers on the Blazor top bar, eliminated all-caps tracked eyebrows above page headings, and replaced generic `"Submit"` / `"Action"` buttons with domain-specific active verbs (`"Release selected pickup"`, `"Approve & release"`, `"Hold pickup"`).
- **Pass 2 Revision:** Consolidated summary figures into a single quiet `1px`-bordered inline metric strip, gave one deliberate focal point (`Ready at counter` count + primary brand CTA), verified all badges pair icons + text + borders (High-Contrast safe), and confirmed graceful solid chrome fallback for Linux Wayland kiosks without Mica.

---

## 10. Engineering Handoff Plan
1. **ASP.NET Core 9 Blazor Web App -> Hand off to `web-frontend-agent` (Pod 05):**
   - Install `Microsoft.FluentUI.AspNetCore.Components` (v5) and `Microsoft.FluentUI.AspNetCore.Components.Icons`.
   - Copy generated `tokens.css` into `wwwroot/css/tokens.css`, wire `fluent-bridge.css`, and enforce Blazor render-mode discipline, antiforgery tokens on mutating actions, and XSS-safe encoding.
2. **.NET 10 Avalonia UI Kiosk (Linux & Windows) -> Direct Cross-Platform XAML Implementation:**
   - Copy `ThemeTokens.Avalonia.axaml` to `Themes/ThemeTokens.Avalonia.axaml` and apply `App.axaml` with `FluentTheme DensityStyle="Compact"`.
   - Wire `Design.DataContext` on every View, bind `DataGrid` inside `*` `Grid` rows, and verify `dotnet build` + Linux/Windows DPI scaling (`100%–200%`).
3. **Automated UI & Accessibility Verification -> `qa-testing-agent` (Pod 08):**
   - Target the stable `data-testid` (Playwright .NET for Blazor) and `AutomationProperties.AutomationId` (Avalonia Headless / FlaUI) hooks listed in Section 5.
