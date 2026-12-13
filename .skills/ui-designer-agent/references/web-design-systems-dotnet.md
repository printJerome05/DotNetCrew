# Web `.NET` Design Systems Guide (Blazor, MVC, Razor Pages, Web Forms & SPAs)

> Reference for `ui-designer-agent`. Load when choosing a Blazor component suite, bridging `tokens.json` into CSS/Tailwind/Bootstrap, or modernizing ASP.NET Core MVC, Razor Pages, or Legacy ASP.NET Web Forms (`.aspx`).

---

## 1. Blazor Component Library Decision Matrix (`.NET 8 / 9 / 10`)

Choose the library that fits the product's visual language, accessibility bar, and data density—never mix two competing component suites in the same app:

| Library | Visual Language | Theming & Token Model | Strengths | Best Fit |
| :--- | :--- | :--- | :--- | :--- |
| **Fluent UI Blazor v5** (`Microsoft.FluentUI.AspNetCore.Components`) | **Fluent 2** (Default recommended) | Native W3C Web Components + CSS Design Tokens (`--color-neutral-background-1`, corner radius, elevation, localization) | Strongest WCAG 2.2 accessibility, low CPU overhead, seamless visual match with Windows 11 / WinUI 3 / Avalonia `FluentTheme` / Microsoft 365 | Enterprise internal apps, paired Desktop+Web `.NET` suites, Microsoft-ecosystem SaaS |
| **MudBlazor** | **Material Design** (customizable) | Strongly-typed C# **`MudTheme`** object (`PaletteLight`, `PaletteDark`, `Typography`, `LayoutProperties`) via `CascadingParameter` | Pure C# DX (minimal JS), rapid velocity, clean `MudDataGrid`, built-in dark mode toggle | Teams wanting fast C#-first UI authoring with Material aesthetics |
| **Radzen.Blazor** | Multi-theme (**Fluent**, Material, Standard, Dark variants) | Pre-compiled theme CSS + CSS variable overrides + Radzen Blazor Studio visual tooling | Heavyweight CRUD `RadzenDataGrid` (grouping, freezing, inline edit, EF/OData integration) | Data-grid-heavy back-office CRUD portals |
| **Bootstrap 5 / Tailwind + `QuickGrid`** | Custom / Brand-Owned | Direct CSS custom properties (`tokens.css`) + Razor CSS Isolation (`.razor.css`) | Zero framework lock-in, tiny Static SSR payload, full aesthetic freedom | Public/editorial apps, Static SSR Blazor, or strict custom brand systems |

### Bridging `tokens.json` Into Each Blazor Suite
- **Fluent UI Blazor v5:** Load generated `tokens.css` and map brand ramp + corner radius + density tokens onto Fluent design token CSS variables; pair with `<FluentDesignTheme Mode="DesignThemeModes.System" OfficeColor="..." />` or custom accent token.
- **MudBlazor:** Generate `AppMudTheme.cs` via `Convert-DesignTokens.ps1 -Target mudblazor` and pass it into `<MudThemeProvider Theme="@AppMudTheme.Instance" @bind-IsDarkMode="@_isDarkMode" />`.
- **Radzen:** Select `fluent` / `fluent-dark` base stylesheet and override semantic `--rz-*` CSS custom properties from `tokens.css` so spacing and brand colors stay synchronized with desktop apps.

---

## 2. ASP.NET Core MVC & Razor Pages (`.cshtml`)

### CSS Architecture & Token Bridging
1. **Never Introduce a Competing CSS Framework Mid-Project:** Inspect `_Layout.cshtml`, `wwwroot/css/`, `package.json`, and `libman.json` first.
2. **Bootstrap 5 Bridge:** Load generated `tokens.css` **after** `bootstrap.min.css` and map semantic tokens onto Bootstrap CSS variables (`--bs-body-bg: var(--color-neutral-background-1); --bs-primary: var(--color-brand-background); --bs-border-radius: var(--radius-control);`)—never scatter `!important` overrides.
3. **Tailwind CSS v4 Bridge:** Map generated CSS variables directly inside `@theme { --color-canvas: var(--color-neutral-background-1); --color-brand: var(--color-brand-background); --radius-control: var(--radius-control); }` so utility classes (`bg-canvas`, `text-ink`, `rounded-control`) stay synced with desktop XAML tokens.
4. **Razor CSS Isolation (`.cshtml.css` / `.razor.css`):** Keep page-specific grid templates and structural overrides scoped to the component/view, referencing only semantic `var(--...)` tokens from `tokens.css`.

### Razor Pages vs MVC Layout Ergonomics
- Keep `_Layout.cshtml` clean: semantic `<header>`, `<nav>`, `<main id="main-content">`, and skip-to-content link (`<a class="skip-link" href="#main-content">Skip to content</a>`).
- Use `ViewComponent`s (MVC) or partial tag helpers (`<partial name="_StatusBanner" />`) for reusable chrome (`PageHeader`, `FilterBar`, `EmptyState`, `PaginationBar`).
- Design slide-over detail drawers using native HTML `<dialog>` + backdrop (`OverlayCornerRadius = 8px`, Escape dismissal, focus restoration) rather than heavy JS modal plugins.
- Hand off all `.cshtml` Tag Helpers, antiforgery verification, and `Test-RazorAndWebAssets.ps1` execution to `web-frontend-agent` (Pod 05).

---

## 3. Legacy ASP.NET Web Forms (`*.aspx`, `*.master`, `App_Themes`)

Legacy `.NET Framework 4.x` Web Forms portals can be modernized visually **without** breaking ViewState, postback event validation, or `UpdatePanel` mechanics:
1. **CSS Custom Properties Inside `App_Themes` or `Site.Master`:** Link generated `tokens.css` first in `Site.Master`, then style `.btn-primary`, `.data-grid`, and `.form-field` classes cleanly via `CssClass` attributes on `<asp:Button>`, `<asp:GridView>`, and `<asp:TextBox>`.
2. **Avoid Inline `BackColor` / `ForeColor` / `Font-Size` Server Control Attributes:** Inline server attributes emit hardcoded HTML `style="..."` that defeat theming and Dark Mode. Replace them with semantic `CssClass` + `UseAccessibleHeader="true"` on `<asp:GridView>` (renders proper `<thead>`/`<th scope="col">`).
3. **Accessible Form Labels:** Pair `<asp:Label AssociatedControlID="txtAccount" ... />` with every input so Web Forms emits real `<label for="..._txtAccount">` elements even with `ClientIDMode="Predictable"`.
4. **Progressive Modernization Path:** Modernize layout shell, typography (`Segoe UI Variable`), spacing (`8px/12px`), table readability (`tabular-nums`), and validation summaries (`<asp:ValidationSummary CssClass="alert-danger" />`) while preserving Web Forms server lifecycle.

---

## 4. `.NET`-Backed SPAs (React / Angular / Vue + ASP.NET Core BFF)

- Import the exact same generated `tokens.css` in the SPA root (`main.tsx` / `styles.scss`) so a React/Angular/Vue web frontend shares 100% visual parity with companion WinForms/WPF/WinUI/MAUI desktop apps.
- If using React with Fluent 2, pair directly with `@fluentui/react-components` (v9) whose token names match our semantic schema verbatim.
- Coordinate RFC 9457 `ValidationProblemDetails` field-error rendering, BFF cookie auth, and CSRF headers with `web-frontend-agent` (Pod 05) and `backend-dotnet-agent` (Pod 03).
