# Unified Fluent 2 Design System — Summary

## Key Recommendations

1. **Best Blazor Component Library for Fluent 2:**
   **`Microsoft.FluentUI.AspNetCore.Components`** (paired with `Microsoft.FluentUI.AspNetCore.Components.Icons`).
   - Official Microsoft-backed, MIT-licensed library implementing Fluent 2 design tokens, accessibility, and full ASP.NET Core 9 render-mode support (Static SSR, Interactive Server, WebAssembly, Auto).
   - Use **v4.x** for immediate production stability on ASP.NET Core 9 and keep all styling behind the `--suite-*` CSS custom properties so migrating to v5 (Fluent UI Web Components v3) requires changing only the token bridge section.
2. **Avalonia UI Theme Pairing (.NET 10 Linux/Windows Kiosks):**
   **Built-in `Avalonia.Themes.Fluent` (`FluentTheme`)** customized via Avalonia's native `ResourceDictionary.ThemeDictionaries` (`Light` / `Dark`), plus bundled **Inter** + **JetBrains Mono** fonts for identical cross-platform rendering on Linux and Windows without relying on Windows-only Segoe UI or Mica/Acrylic effects.
3. **Unified Identity, Adaptive Ergonomics:**
   Both platforms share identical brand ramps (`#0F6CBD` Light / `#2886DE` Dark), neutral surface hierarchies, semantic status colors, shadows, and 4px spatial grid, while intentionally adapting density:
   - **Blazor Back-Office:** `14px` body copy, `32px` controls, `4px` radii, compact data grids.
   - **Avalonia Branch Kiosk:** `16px` body copy, `48px` minimum touch targets (`56px` primary CTAs), `8px` radii, generous `24px` card padding.

## Created Output Files

- [`tokens.json`](tokens.json) — Single-source-of-truth W3C DTCG-aligned design tokens (brand & neutral primitives, Light/Dark semantic colors, typography scales, 4px spacing scale, corner radii, elevation shadows, motion curves, and back-office vs. kiosk ergonomic tokens).
- [`fluent2-tokens.css`](fluent2-tokens.css) — Production CSS variables for ASP.NET Core 9 Blazor, including Light/Dark themes (`[data-theme="light"]` / `[data-theme="dark"]`), direct token bridges for `Microsoft.FluentUI.AspNetCore.Components`, density modifiers (`.density-compact`, `.density-touch`), reduced-motion handling, and core card/badge utilities.
- [`DesignTokens.axaml`](DesignTokens.axaml) — Production Avalonia UI (.NET 10) `ResourceDictionary` implementing `ThemeDictionaries` (`Light` and `Dark`), semantic `Color` and `SolidColorBrush` tokens, `BoxShadows`, `SystemAccentColor` FluentTheme overrides, cross-platform font stacks, spacing, radii, and kiosk dimensions.
- [`KioskControlStyles.axaml`](KioskControlStyles.axaml) — Ready-to-merge Avalonia `Styles` defining Fluent 2 kiosk controls (`Button.kiosk-primary`, `Button.kiosk-secondary`, `Button.kiosk-danger`, `TextBox.kiosk-input`, `Border.surface-card`, typography helpers, and status badges) using `{DynamicResource}` for instant Light/Dark theme switching.
- [`design-system-spec.md`](design-system-spec.md) — Full architectural specification covering the Blazor library comparison matrix, cross-platform font & Linux kiosk strategy, ergonomic divergence table, ASP.NET Core 9 & .NET 10 integration snippets, and CI token-generation workflow.
- [`summary.md`](summary.md) — This executive overview.
