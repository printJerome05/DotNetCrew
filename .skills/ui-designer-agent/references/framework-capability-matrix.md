# C# / .NET Cross-Framework UI Capability & Control Mapping Matrix

> Reference for `ui-designer-agent`. Use this matrix to keep designs realistic for each framework's true rendering capabilities and to translate abstract components into exact native controls.

---

## 1. Framework Capability Matrix (All 10 Windows & Web `.NET` UI Stacks)

| Framework | Target Platforms | Native Theme Engine | Dark Mode API | Corner Radius / Blur / Mica | Preview / Design Tool | High-DPI / Responsive Model |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **WinForms (`.NET 8/9/10`)** | Windows | None built-in (`AppTheme` walker + OS theme) | `Application.SetColorMode(SystemColorMode)` (stable `.NET 10`, experimental `.NET 9`) | OS title bar rounded (Win11); controls rectangular unless custom/3rd-party | Visual Studio WinForms Designer (CodeDOM `InitializeComponent`) | `PerMonitorV2` + `TableLayoutPanel` / `FlowLayoutPanel` / `Dock` |
| **WinForms (`.NET Fx 4.x`)** | Windows | None built-in (`AppTheme` walker / DevExpress / Telerik) | Custom palette or 3rd-party skins | Custom GDI+ or 3rd-party | Visual Studio WinForms Designer | `App.config` / `app.manifest` `PerMonitorV2` + `AutoScaleMode.Dpi` |
| **WPF (`.NET 9/10`)** | Windows | **Built-in Fluent Theme** + `ResourceDictionary` | `Application.ThemeMode = System / Light / Dark` | Full `CornerRadius` (`4/8px`), Win11 Fluent Mica chrome | VS XAML Designer + XAML Hot Reload | Vector DIPs (`1/96"`) + `Grid` star sizing |
| **WPF (`.NET Fx 4.x` / `.NET 8`)** | Windows | `ResourceDictionary` (+ optional `WPF-UI` / `MahApps`) | Merged dictionary swap + `{DynamicResource}` | Full `CornerRadius`; Mica via `WPF-UI` / DWM | VS XAML Designer + Hot Reload | Vector DIPs (`1/96"`) + `Grid` |
| **WinUI 3 (`WindowsAppSDK`)** | Windows 10/11 | **Native Fluent 2** (`ThemeDictionaries`) | `RequestedTheme` (`Default/Light/Dark`) | Native `ControlCornerRadius (4)`, `OverlayCornerRadius (8)`, `MicaBackdrop`, `DesktopAcrylicBackdrop` | XAML Hot Reload + Live Visual Tree | Effective pixels (`epx`) + `VisualStateManager` |
| **.NET MAUI** | Windows, Android, iOS, macOS | `ResourceDictionary` + `AppThemeBinding` + Android `<UseMaterial3>` | `Application.UserAppTheme` + `{AppThemeBinding}` | `Border StrokeShape="RoundRectangle 8"`; native OS chrome per target | XAML Hot Reload + Live Preview | Density-independent units + `OnIdiom` / `VisualStateManager` |
| **Avalonia UI** | Windows, Linux, macOS, WASM, Mobile | **`FluentTheme`** (`DensityStyle`, `ColorPaletteResources`) | `RequestedThemeVariant` (`Default/Light/Dark`) | Full `CornerRadius`, `ExperimentalAcrylicBorder` / TransparencyLevelHint | Built-in IDE XAML Previewer (VS, VS Code, Rider) + `Design.DataContext` | Vector DIPs + CSS-like style classes |
| **Uno Platform** | Windows, WASM, Linux, macOS, iOS, Android | WinUI `ThemeDictionaries` + `Uno.Themes.WinUI` (Fluent/Material) | `RequestedTheme` (`Default/Light/Dark`) | Full `CornerRadius`; Fluent/Material elevations | **Uno Hot Design** (live runtime visual designer) + Figma plugin | Effective pixels + `VisualStateManager` / `Responsive` |
| **Blazor Web App (`.NET 8/9/10`)** | Any Browser (SSR / Server / WASM / Auto) | CSS Custom Properties + Fluent UI Blazor v5 / MudBlazor / Radzen | `data-theme="dark"` / `MudTheme` / `FluentDesignTheme` | Full CSS `border-radius`, `backdrop-filter`, container queries | Browser DevTools + Hot Reload + `design-canvas.html` | CSS Grid / Flexbox / Media & Container Queries |
| **ASP.NET Core MVC & Razor Pages** | Any Browser | CSS Custom Properties (`tokens.css`) + Bootstrap 5 / Tailwind | `data-theme="dark"` + `prefers-color-scheme` | Full CSS `border-radius`, `backdrop-filter`, native `<dialog>` | Browser DevTools + Hot Reload + `design-canvas.html` | CSS Grid / Flexbox / Responsive breakpoints |
| **Legacy Web Forms (`.aspx`)** | Any Browser | `App_Themes` / `Site.Master` + `tokens.css` | `data-theme="dark"` via `tokens.css` + semantic `CssClass` | Full CSS (avoid legacy server inline `BackColor`/`Font`) | Browser DevTools + VS Web Forms split view | CSS Grid / Flexbox (replace legacy table layouts) |

---

## 2. Cross-Framework Control Mapping Dictionary

Use this table inside `screen-spec.template.md` so one conceptual screen translates unambiguously across Windows and Web frameworks:

| Design Component | WinForms | WPF | WinUI 3 / Uno | .NET MAUI | Avalonia UI | Blazor (Fluent v5 / Mud) | MVC / Razor / Web Forms |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| **App Navigation Shell** | `SplitContainer` + custom nav `Panel`/`TreeView` | `Grid` rail + `ListBox` / `WPF-UI NavigationView` | `NavigationView` | `Shell` / `FlyoutPage` | `SplitView` + `ListBox` | `FluentNavMenu` / `MudDrawer` + `MudNavMenu` | `<nav>` sidebar + `<main>` |
| **Primary CTA Button** | `Button` (`FlatStyle.Flat`, `AppTheme.PrimaryButton`) | `Button` (`AccentButtonStyle` in `.NET 9` Fluent) | `Button` (`AccentButtonStyle`) | `Button` (`Style="{StaticResource PrimaryButton}"`) | `Button Classes="accent"` | `FluentButton Appearance="Accent"` / `MudButton Color="Primary"` | `<button class="btn-primary">` / `<asp:Button CssClass="btn-primary">` |
| **Text Input + Label** | `Label` + `TextBox` + `ErrorProvider` | `TextBlock` + `TextBox` + `Validation.ErrorTemplate` | `TextBox Header="..."` | `Label` + `Entry` / `Border` | `TextBlock` + `TextBox` + `DataValidationErrors` | `FluentTextField` / `MudTextField` | `<label asp-for>` + `<input>` / `<asp:Label AssociatedControlID>` |
| **Select / Dropdown** | `ComboBox` (`DropDownStyle.DropDownList`) | `ComboBox` | `ComboBox` | `Picker` | `ComboBox` | `FluentSelect` / `MudSelect` | `<select asp-for>` / `<asp:DropDownList>` |
| **High-Density Data Grid** | `DataGridView` (`DoubleBuffered`, `VirtualMode`) | `DataGrid` (virtualized) | CommunityToolkit `DataGrid` / `ItemsRepeater` | `CollectionView` (grid template) | `DataGrid` (`Avalonia.Controls.DataGrid`) | `FluentDataGrid` / `QuickGrid` / `MudDataGrid` / `RadzenDataGrid` | Semantic `<table>` + sticky `<thead>` / `<asp:GridView UseAccessibleHeader="true">` |
| **Slide-Over Detail Pane** | Collapsible right `SplitContainer.Panel2` | Right `Grid` column / animated `Drawer` | `SplitView` (`PanePlacement="Right"`) | Modal sheet / `Grid` detail pane | `SplitView` (`PanePlacement="Right"`) | `FluentDialog` (`Type="Panel"`) / `MudDrawer Anchor="End"` | Native `<dialog class="drawer">` |
| **Inline Error / Status Banner** | Styled `Panel` + icon + `Label` | `Border` + `TextBlock` | `InfoBar` | `Border` + `Label` | `Border Classes="info-bar"` | `FluentMessageBar` / `MudAlert` | `<div role="alert" class="alert-danger">` / `<asp:ValidationSummary>` |
| **Loading Indicator** | `ProgressBar` (`Marquee`) + status text | `ProgressBar IsIndeterminate="True"` | `ProgressRing` / `ProgressBar` | `ActivityIndicator` | `ProgressBar IsIndeterminate="True"` | `FluentSkeleton` / `FluentProgressRing` / `MudSkeleton` | CSS skeleton (`aria-busy="true"`) |
| **Confirmation Dialog** | Modal `Form` (`AcceptButton` / `CancelButton`) | `Window` (`ShowDialog`) | `ContentDialog` | `DisplayAlert` / CommunityToolkit `Popup` | Modal `Window` (`ShowDialog`) | `FluentDialog` / `MudDialog` | Native `<dialog>` |
