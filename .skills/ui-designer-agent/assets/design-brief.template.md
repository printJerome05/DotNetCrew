# Design Brief & Information Architecture (`<Feature / Product Name>`)

## 1. Subject Matter & Domain Context
- **Product / Module:** `<e.g., Warehouse Receiving & Stock Transfer>`
- **Primary User Persona(s):** `<e.g., Receiving clerk on 150% DPI Windows terminal; Operations manager in Edge/Chrome>`
- **Primary Operator Job:** `<One concrete sentence describing the core workflow>`
- **Environment & Constraints:** `<e.g., Barcode scanner keyboard-only flow, intermittent VPN, 1080p–4K mixed DPI monitors>`

## 2. Target C# / .NET Frameworks & UI Kits
| Surface | Framework & TFM | Installed UI Kit | Target Theme Modes |
| :--- | :--- | :--- | :--- |
| Desktop | `<e.g., WinForms net10.0-windows / WPF net9.0 / Avalonia / WinUI 3 / MAUI>` | `<Native / FluentTheme / DevExpress / WPF-UI>` | `Light / Dark / High Contrast` |
| Web | `<e.g., Blazor net9.0 / ASP.NET Core MVC / Razor Pages / Web Forms>` | `<Fluent UI Blazor v5 / MudBlazor / Radzen / Bootstrap 5 / Tailwind>` | `Light / Dark / Forced-Colors` |

## 3. Visual Direction & Density Posture
- **Design Language:** `Fluent 2 / Windows 11` *(default — note any Material 3 or custom brand overrides)*
- **Density Posture:** `Standard` *(general forms/dashboards)* | `Compact` *(high-volume ERP/POS/ledger grids)*
- **Primary Focal Point (One Bold Choice):** `<Where visual emphasis lives while surrounding chrome stays quiet>`
- **Anti-Slop Check:** `<Confirm what generic tropes are explicitly excluded>`

## 4. Information Architecture & Navigation
```text
[Primary Shell]
├── Module A (Default Landing)
│   ├── View A1 — Operational Queue + Slide-Over Detail
│   └── View A2 — Create / Edit Flow
├── Module B
└── Settings (Theme Mode, Density, Shortcuts)
```

## 5. Low-Fi Structural Wireframe
```text
+------------------------------------------------------------------------+
| [Title Bar / Top Chrome]                   [Search / Cmd]  [Theme] [U] |
+------------+-----------------------------------------------------------+
| Nav Rail   | Page Title (Title 28/36)                    [+ Primary]   |
| - Queue    | Concise subtitle                                          |
| - Orders   |-----------------------------------------------------------|
| - Reports  | [Filter v] [Status v] [Search input...]   [Export]        |
|            |-----------------------------------------------------------|
|            | Main Data Grid (tabular-nums)        | Slide-Over Drawer  |
|            | Row 1 ...                            | Selected record    |
|            | Row 2 ...                            | details & actions  |
+------------+-----------------------------------------------------------+
| Status bar / Keyboard hint: Ctrl+K Search · Ctrl+N New · Esc Close     |
+------------------------------------------------------------------------+
```

## 6. Two-Pass Originality Critique (Before Building Prototype)
- **What felt generic in Pass 1?** `<...>`
- **What was revised for this specific domain?** `<...>`
