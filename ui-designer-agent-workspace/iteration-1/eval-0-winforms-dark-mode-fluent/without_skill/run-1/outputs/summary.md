# Modernization Package Summary — WinForms Inventory App (.NET 10 Fluent & Dark Mode)

All design and engineering handoff artifacts have been created without modifying any `.Designer.cs` files.

## Created Files

| File | Purpose |
| :--- | :--- |
| `design-tokens.json` | Complete Windows 11 Fluent Light & Dark color palettes (WCAG AA), typography scale (`Segoe UI Variable Text` / `Cascadia Mono` with fallbacks), `WarehouseCompact` (24px rows) vs `Standard` (32px rows) density metrics, shape tokens, and clerk keyboard shortcut definitions. |
| `AppTheme.cs` | Ready-to-integrate C# .NET 10 WinForms theming engine featuring `Application.SetColorMode` setup, Win32 DWM dark title bar & rounded corners (`DwmSetWindowAttribute`), dark scrollbars (`SetWindowTheme`), semantic `ControlRole` extension (`WithRole`), cached GDI+ `Font` pool, double-buffered `DataGridView` styling, `FluentToolStripRenderer`, live OS theme sync, High Contrast bypass, and Visual Studio Designer safety. |
| `wireframe.md` | High-density inventory workbench ASCII wireframe, WinForms container/docking blueprint, DataGridView column sizing spec, zero-mouse barcode receiving & cycle-count keyboard workflows, and UI state treatments. |
| `wireframe.html` | Standalone interactive HTML prototype matching the exact tokens and density modes—supports live Light/Dark toggle (`F9`), Compact/Standard toggle (`F8`), collapsible Inspector (`F4`), Quick Scan strip (`F3`), Search (`Ctrl+K`), and `↑/↓`/`+`/`-` keyboard operation. |
| `handoff-spec.md` | Desktop engineer implementation guide covering `.csproj` PerMonitorV2 DPI configuration, `Program.cs` initialization, Designer-safe wiring (`OnLoad`/`OnDpiChanged`), custom `DataGridView` painting & virtual mode notes, `ProcessCmdKey` keyboard architecture, USB HID barcode scanner ergonomics, GDI+ handle hygiene, and QA acceptance tests. |

## Key Design Decisions
- **Designer Preservation:** Styling and semantic roles are attached outside `InitializeComponent()`, keeping Visual Studio WinForms Designer 100% functional.
- **High-Density First:** Defaults to `WarehouseCompact` (24px grid rows, monospace tabular SKU/bin/quantity columns, inline Quick Scan strip) with a one-key toggle (`F8`) to `Standard` density.
- **Native Chrome + Solid Fluent Surfaces:** Uses Windows 11 DWM immersive dark mode and rounded corners on the window frame while keeping solid Fluent surfaces in the client area so high-density `DataGridView` scrolling remains flicker-free and fast.
