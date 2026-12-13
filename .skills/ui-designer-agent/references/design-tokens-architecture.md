# Design Tokens Architecture (W3C DTCG -> Every C# / .NET UI Stack)

> Reference for `ui-designer-agent`. Anchored on **Microsoft Fluent 2 Design Tokens** (`https://fluent2.microsoft.design/design-tokens`) and the **W3C Design Tokens Community Group (DTCG)** JSON specification (`https://tr.designtokens.org/format/`).

---

## 1. Two-Layer (Plus Component) Token Hierarchy

Never scatter raw hex values (`#0F6CBD`) or arbitrary pixel sizes (`13px`, `17px`) across XAML, CSS, or WinForms code. Structure tokens in clear layers:

1. **Global Tokens (Primitives):** Context-agnostic raw scales—color ramps (`brand.80`, `neutral.100`), spacing steps (`space.4`, `space.8`, `space.12`), radii (`radius.4`, `radius.8`), and type sizes (`fontSize.12`..`68`). Never referenced directly by UI views.
2. **Alias Tokens (Semantic):** Intent-driven names referencing global primitives that switch automatically between **Light**, **Dark**, and **High Contrast** modes:
   - Surfaces: `colorNeutralBackground1` (primary canvas), `colorNeutralBackground2` (subtle secondary chrome/nav), `colorNeutralBackground3` (inset/recessed), `colorNeutralBackgroundElevated` (dialogs/flyouts).
   - Foregrounds: `colorNeutralForeground1` (primary ink), `colorNeutralForeground2` (secondary metadata), `colorNeutralForegroundDisabled`, `colorNeutralForegroundOnBrand`.
   - Strokes: `colorNeutralStroke1` (interactive control borders), `colorNeutralStroke2` (subtle hairline dividers), `colorStrokeFocus2` (keyboard focus ring).
   - Brand: `colorBrandBackground`, `colorBrandBackgroundHover`, `colorBrandBackgroundPressed`, `colorBrandForeground1`.
   - Semantic Status: `colorStatusSuccess*`, `colorStatusWarning*`, `colorStatusDanger*`, `colorStatusInfo*` (each with `Background` + `Foreground` + `Border` triplets so dark mode lowers saturation and keeps `>= 4.5:1` contrast).
3. **Component Tokens (Optional Overrides):** Only introduce component-scoped tokens when a specific control needs divergence (e.g., `controlCornerRadius = 4px`, `overlayCornerRadius = 8px`, `gridRowHeightCompact = 32px`, `gridRowHeightStandard = 40px`).

---

## 2. Canonical `tokens.json` Format (Consumed by `Convert-DesignTokens.ps1`)

The pod's generator (`../scripts/Convert-DesignTokens.ps1`) and contrast linter (`../scripts/Test-DesignConformance.ps1`) consume a clean DTCG-aligned JSON schema (`../assets/tokens.template.json`):

```json
{
  "$schema": "https://tr.designtokens.org/format/",
  "meta": {
    "name": "Northwind Fluent 2",
    "designLanguage": "Fluent2",
    "density": "standard"
  },
  "global": {
    "color": { "brand80": { "$value": "#0F6CBD", "$type": "color" } },
    "spacing": { "xxs": { "$value": "2px", "$type": "dimension" }, "s": { "$value": "8px", "$type": "dimension" } },
    "radius": { "none": { "$value": "0px", "$type": "dimension" }, "control": { "$value": "4px", "$type": "dimension" }, "overlay": { "$value": "8px", "$type": "dimension" } },
    "typography": {
      "fontFamilyBase": { "$value": "'Segoe UI Variable', 'Segoe UI', system-ui, -apple-system, sans-serif", "$type": "fontFamily" },
      "fontFamilyMono": { "$value": "'Cascadia Code', 'Consolas', monospace", "$type": "fontFamily" }
    }
  },
  "themes": {
    "light": {
      "colorNeutralBackground1": { "$value": "#FFFFFF", "$type": "color" },
      "colorNeutralForeground1": { "$value": "#242424", "$type": "color" }
    },
    "dark": {
      "colorNeutralBackground1": { "$value": "#202020", "$type": "color" },
      "colorNeutralForeground1": { "$value": "#FFFFFF", "$type": "color" }
    },
    "highContrast": {
      "colorNeutralBackground1": { "$value": "#000000", "$type": "color" },
      "colorNeutralForeground1": { "$value": "#FFFFFF", "$type": "color" }
    }
  },
  "contrastPairs": [
    { "foreground": "colorNeutralForeground1", "background": "colorNeutralBackground1", "minRatio": 4.5, "label": "Primary body text on canvas" }
  ]
}
```

### Why `contrastPairs` Matters
Declaring explicit `contrastPairs` in `tokens.json` lets `Test-DesignConformance.ps1` compute exact WCAG 2.1/2.2 relative luminance ratios across **every theme mode (`light`, `dark`, `highContrast`)** automatically—catching dark-mode low-contrast regressions before a single view is coded.

---

## 3. Fluent 2 Spacing, Radius & Density Scales

### Spacing Ramp (4px Base Grid + Optical Exceptions)
| Token | Value | Primary Usage |
| :--- | :--- | :--- |
| `spacingXXS` | `2px` | Optical micro-adjustments, tight icon/text alignment |
| `spacingXS` | `4px` | Compact badge padding, tight inline gaps |
| `spacingSNudge` | `6px` | Optical compact button/input vertical padding |
| `spacingS` | `8px` | Sibling controls (adjacent buttons), label-to-input, control-to-flyout |
| `spacingMNudge` | `10px` | Optical medium cell padding in dense grids |
| `spacingM` | `12px` | Control-to-helper text, gutter between distinct groups, card internal padding |
| `spacingL` | `16px` | Standard panel padding, section breaks |
| `spacingXL` | `20px` | Page gutter on compact desktop/tablet |
| `spacingXXL` | `24px` | Major page section spacing, dialog padding |
| `spacingXXXL` | `32px` | Page outer margins on wide desktop (`1440px+`) |

### Density Posture (`Standard` vs `Compact`)
Enterprise `.NET` apps often serve high-throughput operators (ERP, POS, trading, claims). Switch density cleanly without inventing new tokens:
- **Standard Density (Default):** `32px` control height (Windows) / `36–40px` (Web/Touch), `40px` grid row height, `16px` container padding.
- **Compact Density (Power-User / ERP / POS):** `28px` control height, `30–32px` grid row height, `12px` container padding, `12px` / `14px` body scale with `tabular-nums`.

---

## 4. How Tokens Project Into Every C# / .NET Framework

| Target Framework | Generated Output from `Convert-DesignTokens.ps1` | Runtime Theme Switching Mechanism |
| :--- | :--- | :--- |
| **MVC / Razor Pages / Blazor / Web Forms / Tailwind** | `tokens.css` (`:root`, `[data-theme="dark"]`, `@media (prefers-color-scheme: dark)`, `@media (forced-colors: active)`) | Toggle `data-theme="dark"` on `<html>` or respect OS `prefers-color-scheme`; Tailwind v4 maps `--color-*` straight to CSS vars |
| **WPF (`.NET 9/10` & `.NET Fx 4.x`)** | `ThemeTokens.Light.xaml` & `ThemeTokens.Dark.xaml` (`SolidColorBrush` + `CornerRadius` + `Thickness` + `sys:Double`) | Pair with `Application.Current.ThemeMode` (`.NET 9+`) or swap merged `ResourceDictionary` + `{DynamicResource ...}` |
| **WinUI 3 / Uno Platform** | `ThemeTokens.WinUI.xaml` (`ResourceDictionary.ThemeDictionaries` with `Default`, `Light`, `HighContrast`) | Automatic via `RequestedTheme` (`ElementTheme.Default` / `Light` / `Dark`) + `{ThemeResource ...}` |
| **.NET MAUI** | `ThemeTokens.Maui.xaml` (`Color` + `x:Double` + `CornerRadius` keys) | `{AppThemeBinding Light={StaticResource ...}, Dark={StaticResource ...}}` + `Application.Current.UserAppTheme` |
| **Avalonia UI** | `ThemeTokens.Avalonia.axaml` (`ResourceDictionary.ThemeDictionaries` with `Light` / `Dark` + `ColorPaletteResources`) | Automatic via `Application.RequestedThemeVariant` (`ThemeVariant.Default` / `Light` / `Dark`) + `{DynamicResource ...}` |
| **WinForms (C# & VB.NET)** | `AppTheme.cs` / `AppTheme.vb` (static palette structs, `Color`, `Padding`, spacing ints, safe `Font` factory) | `.NET 9/10`: `Application.SetColorMode(SystemColorMode.System)` + `AppTheme.Apply(form)` walker; `.NET Fx 4.x`: palette walker |
| **MudBlazor** | `AppMudTheme.cs` (`MudTheme` with `PaletteLight`, `PaletteDark`, `Typography`, `LayoutProperties`) | `<MudThemeProvider Theme="_theme" @bind-IsDarkMode="_isDark" />` |

---

## 5. High-Contrast & Forced-Colors Rules

- Never rely on `box-shadow` alone to separate cards, inputs, or modals—High Contrast / Windows Contrast Themes strip shadows. Always include a `1px` semantic border (`colorNeutralStroke1` / `colorNeutralStroke2`).
- Never communicate status (error, warning, approved, overdue) by color alone—always pair with an icon or explicit text label.
- On the Web, avoid `forced-color-adjust: none` except on deliberate color swatches. On Windows XAML, provide a `HighContrast` dictionary entry using `SystemColorWindowTextColor` / `SystemColorHighlightColor` semantics.
