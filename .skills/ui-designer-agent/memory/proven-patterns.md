# `ui-designer-agent` — Proven Patterns

## 1. Unified Desktop + Web Token Pipeline
Maintain a single W3C DTCG `tokens.json` (global primitives -> semantic aliases for `light`, `dark`, and `highContrast`) and generate framework-specific outputs deterministically with `./scripts/Convert-DesignTokens.ps1`:
- **Web (MVC / Razor Pages / Blazor / Web Forms / Tailwind):** `tokens.css` using `:root`, `[data-theme="dark"]`, and `@media (forced-colors: active)`.
- **XAML (WPF / WinUI 3 / MAUI / Avalonia / Uno):** `ThemeTokens.Light.xaml` and `ThemeTokens.Dark.xaml` `ResourceDictionary` files referencing semantic keys.
- **WinForms (C# & VB.NET):** Static `AppTheme.cs` / `AppTheme.vb` exposing `Color`, `Padding`, spacing constants, and cached/disposable `Font` factories compatible with `Option Strict On`.
- **MudBlazor:** Strongly-typed `AppMudTheme.cs` mapping semantic tokens onto `PaletteLight`, `PaletteDark`, `Typography`, and `LayoutProperties`.

## 2. Enterprise Operational Shell Archetype
Across Windows and Web line-of-business apps, structure primary workspaces with:
1. **Left `NavigationView` / Collapsible Rail (`240px` expanded / `48px` compact)** for primary modules.
2. **Quiet Page Header (`Title 28/36` + concise subtitle + 1 primary CTA + secondary overflow)** — no giant marketing hero banners inside operational tools.
3. **Command / Filter Bar (`8px` sibling gap, `12px` group gap)** directly above the primary grid.
4. **High-Density Data Surface** (`tabular-nums`, right-aligned numerics, sticky headers, keyboard navigation) paired with a **Slide-Over Detail Drawer / Split Pane** rather than disruptive full-page jumps or stacked modal chains.

## 3. Dual-Surface Browser Prototyping Before Code
Before editing `.Designer.*`, `.xaml`, `.cshtml`, or `.razor`, clone `./assets/design-canvas.html` into `./scratch/` and verify:
- Desktop chrome at `100%`, `150%`, and `200%` DPI scale factors (catching label truncation early).
- Web responsive breakpoints at `1440px`, `768px`, and `390px`.
- Light, Dark, and High-Contrast polarity plus all 5 UI states (`Populated`, `Loading`, `Empty`, `Validation Error`, `Submitting`).
