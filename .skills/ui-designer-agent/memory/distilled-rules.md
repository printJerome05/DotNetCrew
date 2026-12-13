# `ui-designer-agent` — Distilled Rules (`<= 120` lines hard cap)

## Default Visual System & Restraint
- Default to **Fluent 2 / Windows 11** across Windows and Web `.NET` apps unless the user specifies Material 3 or a custom brand guide; keep one semantic token set (`tokens.json`) as single source of truth.
- Enforce two-layer tokens (global primitives -> semantic aliases); never let views, XAML styles, or WinForms theme helpers hardcode raw hex literals outside the token source.
- Reserve brand accent colors for primary CTAs, active navigation indicators, and keyboard focus rings—never paint large application canvases with saturated brand fills.
- Spend visual boldness in one deliberate focal point per screen and eliminate AI clichés (identical shadow-heavy card grids, all-caps tracked eyebrows on every header, decorative gradients, or vague "Submit" buttons).

## Typography, Spacing & Geometry
- Anchor Windows apps on `Segoe UI Variable` and Web apps on `Segoe UI Variable, Segoe UI, system-ui, sans-serif` with the Fluent 2 ramp (`Caption 12/16`, `Body 14/20`, `Body Strong 14/20`, `Subtitle 20/28`, `Title 28/36`, `Title Large 40/52`, `Display 68/92`).
- Apply `tabular-nums` (or aligned monospaced figures in desktop grids) to all currency, quantity, timestamp, and invoice ID columns.
- Follow the 4px spacing grid (`8px` between sibling controls and header-to-control; `12px` between distinct groups or secondary descriptions; `2/6/10px` optical exceptions only).
- Standardize corner radii: `ControlCornerRadius = 4px` for in-page controls, `OverlayCornerRadius = 8px` for windows/dialogs/flyouts/cards, and `0px` on touching split edges or maximized windows.

## Windows Desktop & Cross-Platform XAML Craft
- **WPF (`.NET 9/10`):** Opt into native Fluent styling via `Application.ThemeMode="System"` (or `Light`/`Dark`) and bind custom elements to `{DynamicResource ApplicationBackgroundBrush}` / `{DynamicResource TextFillColorPrimaryBrush}` instead of static hex brushes.
- **WinForms (`.NET 9/10`):** Call `Application.SetColorMode(SystemColorMode.System)` before creating any form (`WFO5001` suppression only on `.NET 9`; stable in `.NET 10`), and centralize fonts/padding/colors in a generated `AppTheme` helper without leaking GDI+ `Font`/`Brush` handles.
- **WinUI 3 & Materials:** Use Mica strictly on the base window layer (graceful solid fallback when unfocused) and Acrylic only on transient flyouts/menus; never stack translucent layers.
- **.NET MAUI:** Split `Colors.xaml` and `Styles.xaml`, bind light/dark via `{AppThemeBinding}`, prefer `Border` over `Frame` and `CollectionView` over `ListView`, and enable `<UseMaterial3>true</UseMaterial3>` for native Android fidelity on `.NET 10+`.
- **Avalonia & Uno:** Use Avalonia `FluentTheme` with `DensityStyle="Compact"` for data-heavy enterprise screens and `ColorPaletteResources` overrides; pair `d:DataContext` / `Design.DataContext` so IDE previewers and Uno Hot Design render realistic domain data.

## Web `.NET` Design Systems
- Match the project's existing UI stack: use **Fluent UI Blazor v5** (CSS design tokens + WCAG 2.2 Web Components) for Microsoft-ecosystem apps, **MudBlazor** (`MudTheme` C# object) for fast Material C# workflows, **Radzen.Blazor** for CRUD/data-grid-heavy portals, and CSS custom-property bridging for Bootstrap 5 / Tailwind / MVC / Razor Pages / legacy Web Forms (`.aspx`).

## Process, Accessibility & Handoff
- Complete all **5 UI states** on every data screen (`Populated`, `Loading`, `Empty`, `Validation Error`, `Submitting`) and run a **Nielsen 10 Heuristics** check (zero Severity 3–4 issues) before engineering handoff.
- Enforce WCAG 2.2 AA contrast (`>= 4.5:1` normal text, `>= 3:1` large text and UI boundaries) and annotate `TabIndex`/focus order, mnemonics/shortcuts, `AutomationId`/`AccessibleName`/`data-testid` in every screen spec.
- Hand off WinForms/WPF implementation to `winforms-desktop-agent` and Razor/Blazor/SPA implementation to `web-frontend-agent` via `../_shared/blackboard/03-contracts.md`—never bypass WinForms Designer or Razor security scanners.
