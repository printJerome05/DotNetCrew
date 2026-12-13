# Unified Fluent 2 Design System Specification

**Suite Targets:**
- **Back-Office Portal:** ASP.NET Core 9 Blazor Web App (Desktop browsers — keyboard & mouse, high information density)
- **Branch Kiosk Client:** .NET 10 Avalonia UI Desktop Application (Linux & Windows touchscreen/kiosk terminals)

---

## 1. Blazor Component Library Recommendation

### Primary Recommendation: **Microsoft Fluent UI Blazor (`Microsoft.FluentUI.AspNetCore.Components`)**

For a C# suite standardizing on **Fluent 2** across Blazor and Avalonia, **`Microsoft.FluentUI.AspNetCore.Components`** is the strongest choice:

| Criterion | Fluent UI Blazor (Recommended) | MudBlazor | Radzen Blazor | Commercial (Syncfusion / Telerik) |
| :--- | :--- | :--- | :--- | :--- |
| **Fluent 2 Alignment** | **Native** — Microsoft's official Fluent UI design tokens, typography ramp, elevation, and interaction states. | Material Design 3 (requires heavy custom theming to mimic Fluent). | Generic enterprise aesthetic; Fluent theme is an approximation. | Includes Fluent themes, but styled independently of Fluent Web Components. |
| **ASP.NET Core 9 Support** | First-class support for Static SSR, Interactive Server, WebAssembly, and Auto render modes. | Strong Blazor support; primarily interactive modes. | Strong Blazor support. | Strong Blazor support. |
| **Token Customization** | Exposes CSS custom properties (`--accent-base-color`, `--fill-color`, `--control-corner-radius`, etc.) and `<FluentDesignTheme>` for runtime Light/Dark switching. | C# `MudTheme` object (requires bridging from JSON tokens). | CSS variable overrides. | ThemeStudio / SCSS variables. |
| **Back-Office Components** | `FluentDataGrid` (built on `QuickGrid`), `FluentDialog`, `FluentToast`, `FluentNavMenu`, `FluentTabs`, `FluentWizard`, `FluentSplitter`, `FluentAutocomplete`, `FluentIcons` (Fluent System Icons). | Very rich component set & strong community. | Very rich data/chart components. | Broadest enterprise grid/chart suite. |
| **Accessibility** | Built on Fluent Web Components with WCAG 2.1 AA keyboard navigation, ARIA roles, and high-contrast focus rings. | Good accessibility. | Good accessibility. | Good accessibility. |
| **License & Cost** | MIT (Open Source, Microsoft-backed). | MIT (Open Source). | MIT (Open Source). | Paid per-developer commercial license. |

#### Version Guidance for ASP.NET Core 9
- **Production today:** Use **`Microsoft.FluentUI.AspNetCore.Components` v4.x** (stable, battle-tested on .NET 8/9, ships with `Microsoft.FluentUI.AspNetCore.Components.Icons`). Note that v4 wraps Fluent UI Web Components v2 (FAST-based) styled to Fluent 2 tokens.
- **Forward path:** Track **`Microsoft.FluentUI.AspNetCore.Components` v5** (built directly on Fluent UI Web Components v3 / pure Fluent 2). By isolating all application styling behind the `--suite-*` CSS tokens in `fluent2-tokens.css` and keeping the library mapping in one bridge section, upgrading from v4 to v5 requires updating only the bridge mappings — not your Razor pages.
- **When to consider a commercial add-on:** If back-office managers require Excel-like pivot grids, Gantt charts, or advanced BI charting beyond `FluentDataGrid`, pair Fluent UI Blazor with a targeted chart/grid library rather than replacing the Fluent 2 shell.

### Avalonia UI Theme Pairing (.NET 10)
- **Built-in `Avalonia.Themes.Fluent` (`FluentTheme`)** is recommended as the baseline for .NET 10 kiosks: lightweight, officially maintained by the Avalonia team for every .NET release, zero third-party lag on .NET 10, and easily themed via `ResourceDictionary.ThemeDictionaries` (`Light` / `Dark`) and `SystemAccentColor` overrides (`DesignTokens.axaml`).
- **Optional alternative (`FluentAvaloniaUI`):** Consider `FluentAvalonia` only if the kiosk requires complex WinUI 3 controls absent from core Avalonia (such as `NavigationView`, `ContentDialog`, or `InfoBar`). Verify .NET 10 / Avalonia 11.x package compatibility before adopting it for Linux kiosk builds.

---

## 2. Shared Fluent 2 Visual Architecture

Both applications share one canonical token file (`tokens.json`) implementing Fluent 2 foundations:

### 2.1 Color System (Light & Dark Parity)
- **Brand Ramp (`brand.10` – `brand.160`):** Anchored on Fluent 2 Communication Blue (`#0F6CBD` in Light mode, shifted to `#2886DE` / `#479EF5` in Dark mode to preserve >= 4.5:1 WCAG AA contrast on dark surfaces).
- **Neutral Layering:**
  - **Light mode:** Cool neutral canvas (`#F5F5F5`) with elevated white surface cards (`#FFFFFF`) and subtle hairline borders (`#EBEBEB` / `#D1D1D1`).
  - **Dark mode:** Deep neutral canvas (`#141414`), subtle navigation surface (`#1F1F1F`), elevated card surface (`#292929`), interactive controls (`#333333`), crisp white primary text (`#FFFFFF`).
- **Semantic Status Tokens:** Dedicated `Success`, `Warning`, `Danger`, and `Info` sets, each defining a tinted background, high-contrast foreground, and matching border for both Light and Dark themes. Never rely on color alone — pair status colors with Fluent System Icons (`CheckmarkCircle`, `Warning`, `ErrorCircle`, `Info`).

### 2.2 Typography & Linux/Windows Font Parity
- **The Cross-Platform Font Problem:** Windows ships `Segoe UI Variable` (the Fluent 2 default), whereas Linux kiosks typically ship `DejaVu Sans`, `Ubuntu`, or `Noto Sans`. Falling back to arbitrary Linux system fonts breaks text wrapping, line heights, and visual cohesion with the Blazor portal.
- **Solution:**
  - **Avalonia Kiosk (.NET 10):** Bundle **Inter** (via the `Avalonia.Fonts.Inter` NuGet package or embedded `avares://Suite.Kiosk.UI/Assets/Fonts#Inter`) and **JetBrains Mono** for tabular IDs/prices/receipt codes. Inter's proportions and x-height align closely with Segoe UI Variable while guaranteeing pixel-consistent metrics across Linux (X11/Wayland/DRM) and Windows kiosks.
  - **Blazor Back-Office (ASP.NET Core 9):** Prefer `'Segoe UI Variable', 'Segoe UI', 'Inter', 'Noto Sans', sans-serif` (optionally self-hosting Inter WOFF2 if strict macOS/Linux browser parity is desired).
  - **Shared Fluent 2 Type Scale:** Both platforms map identically to `Caption2 (10px)`, `Caption1 (12px)`, `Body1 (14px)`, `Body2 (16px)`, `Subtitle1 (20px)`, `Title3 (24px)`, `Title2 (28px)`, `Title1 (32px)`, and `Display (40px)`.

### 2.3 Elevation, Shape, and Motion
- **4px Spatial Grid:** All margins, paddings, and gaps derive from multiples of `4px` (`Space1` = 4px through `Space16` = 64px).
- **Elevation (`Shadow2` – `Shadow28`):** Ambient + key directional shadows using Fluent 2 opacity curves (14%/12% in Light mode; doubled to 28%/24% in Dark mode so depth remains legible on dark canvases).
- **Motion:** Fast, crisp Fluent curves (`150ms–200ms` transitions, decelerate on enter, accelerate on exit) with automatic `prefers-reduced-motion` degradation in CSS and low-cost transitions for low-power Linux kiosk hardware.

---

## 3. Intentional Ergonomic Divergence: Back-Office vs. Branch Kiosk

"Unified look-and-feel" means **identical brand identity, color semantics, iconography, and typography hierarchy**, while intentionally adapting **density and hit targets** to the input modality:

| Attribute | Back-Office Web (Blazor / ASP.NET Core 9) | Branch Kiosk (Avalonia / .NET 10) |
| :--- | :--- | :--- |
| **Primary Input** | Mouse + Keyboard shortcuts | Touchscreen (finger) + barcode/card scanner |
| **Base Body Font** | `14px` (`Body1`) | `16px` (`Body2`) — legible at arm's length |
| **Control Height** | `32px` (`28px` in `.density-compact`) | `48px` minimum (`56px` for primary CTAs) |
| **Control Corner Radius** | `4px` (`RadiusMd`) | `8px` (`RadiusLg`) — friendlier touch affordance |
| **Card Padding** | `16px` (`Space4`) | `24px` (`Space6`) |
| **Table / List Row Height** | `36px` (`FluentDataGrid`) | `56px` (touch-selectable rows) |
| **Header Height** | `48px` | `64px` (persistent branch status + help/reset) |
| **Iconography** | Fluent System Icons (16px / 20px Regular & Filled) | Fluent System Icons (24px / 28px SVG `PathIcon`) |
| **Theme Switching** | User preference (System / Light / Dark) | Branch config (typically Light for bright lobbies, optional scheduled Dark mode) |

---

## 4. Implementation Guide

### 4.1 ASP.NET Core 9 Blazor Web App Setup

1. **Install NuGet packages:**
   ```bash
   dotnet add package Microsoft.FluentUI.AspNetCore.Components
   dotnet add package Microsoft.FluentUI.AspNetCore.Components.Icons
   ```

2. **Register services in `Program.cs`:**
   ```csharp
   builder.Services.AddFluentUIComponents();
   ```

3. **Include stylesheets in `Components/App.razor`:**
   Load `fluent2-tokens.css` *after* the Fluent UI reboot/component styles so the suite's `--suite-*` and Fluent bridge tokens take precedence:
   ```html
   <head>
       <link rel="stylesheet" href="_content/Microsoft.FluentUI.AspNetCore.Components/css/reboot.css" />
       <link rel="stylesheet" href="css/fluent2-tokens.css" />
       <link rel="stylesheet" href="app.css" />
   </head>
   ```

4. **Synchronize Light/Dark theme with `FluentDesignTheme`:**
   Bind `FluentDesignTheme` and mirror the active mode onto `document.documentElement.dataset.theme` (`"light"` or `"dark"`) so custom `--suite-*` variables and Fluent UI components switch in lockstep:
   ```razor
   <FluentDesignTheme @bind-Mode="@_themeMode"
                      OfficeColor="OfficeColor.Default"
                      CustomColor="#0F6CBD"
                      StorageName="suite-theme" />
   ```

### 4.2 .NET 10 Avalonia UI Branch Kiosk Setup

1. **Configure Fonts in `Program.cs` (for Linux/Windows parity):**
   Add `Avalonia.Fonts.Inter` (or embed your own TTFs under `Assets/Fonts/`):
   ```csharp
   public static AppBuilder BuildAvaloniaApp() =>
       AppBuilder.Configure<App>()
           .UsePlatformDetect()
           .WithInterFont()
           .LogToTrace();
   ```

2. **Wire `FluentTheme`, `DesignTokens.axaml`, and `KioskControlStyles.axaml` in `App.axaml`:**
   ```xml
   <Application xmlns="https://github.com/avaloniaui"
                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                x:Class="Suite.Kiosk.UI.App"
                RequestedThemeVariant="Light">
     <Application.Resources>
       <ResourceDictionary>
         <ResourceDictionary.MergedDictionaries>
           <ResourceInclude Source="avares://Suite.Kiosk.UI/Themes/DesignTokens.axaml" />
         </ResourceDictionary.MergedDictionaries>
       </ResourceDictionary>
     </Application.Resources>

     <Application.Styles>
       <FluentTheme />
       <StyleInclude Source="avares://Suite.Kiosk.UI/Themes/KioskControlStyles.axaml" />
     </Application.Styles>
   </Application>
   ```

3. **Runtime Theme Switching (e.g., Day/Night kiosk policy):**
   ```csharp
   Application.Current!.RequestedThemeVariant = isDark
       ? ThemeVariant.Dark
       : ThemeVariant.Light;
   ```
   Because `KioskControlStyles.axaml` uses `{DynamicResource ...}` for all theme-dependent brushes and shadows, switching `RequestedThemeVariant` updates every open kiosk screen instantaneously without restarting the app.

4. **Linux Kiosk Hardening Notes:**
   - **DPI / Scaling:** Test on target Linux display servers (Wayland/X11/Linux Framebuffer DRM) at 100%, 125%, and 150% scale; keep all dimensions in logical pixels (`48` logical px touch minimum).
   - **No Acrylic/Mica Dependency:** Avoid Windows-only `AcrylicBlur` or `Mica` window transparency for primary readability; rely on solid opaque surface tokens (`SuiteBgCanvasBrush` / `SuiteBgSurfaceBrush`) with subtle borders and shadows so Linux and Windows render identically.
   - **Focus & Touch Feedback:** Keep visible `:pressed` and `:focus-visible` states on every interactive control for accessibility and physical keypad/scanner fallback.

---

## 5. Shared Token Governance & Automation

To prevent visual drift between the Blazor and Avalonia teams, keep `tokens.json` in a shared repository directory (or shared NuGet/npm design-tokens package):

```text
design-tokens/
├── tokens.json                  # Single source of truth (DTCG JSON)
├── scripts/
│   └── generate-tokens.csx      # Or Style Dictionary / small .NET CLI tool
└── dist/
    ├── blazor/fluent2-tokens.css
    └── avalonia/DesignTokens.axaml
```

**Recommended CI Rule:**
1. Developers edit only `tokens.json`.
2. A lightweight .NET build tool (or Style Dictionary v4 custom formatter) deterministically generates `fluent2-tokens.css` and `DesignTokens.axaml`.
3. A CI check verifies `git diff --exit-code` on generated files so Blazor and Avalonia never drift out of sync.
