# Cross-Platform XAML Design Guide (.NET MAUI, Avalonia UI & Uno Platform)

> Reference for `ui-designer-agent`. Load when designing or styling `.NET MAUI`, `Avalonia UI` (`.axaml`), or `Uno Platform` applications targeting Windows, macOS, Linux, iOS, Android, or WebAssembly.

---

## 1. `.NET MAUI` Design System & Material 3 / Fluent Fidelity

Sources: Microsoft Learn `.NET MAUI` Styling & Theming (`https://learn.microsoft.com/en-us/dotnet/maui/user-interface/theming`) and `.NET 10` Material 3 updates.

### Modular ResourceDictionary Layout
Never dump all styles into `App.xaml`. Split dictionaries under `Resources/Styles/`:
- `Colors.xaml` — Global primitives + semantic color tokens (`SurfaceCanvasLight`, `SurfaceCanvasDark`, `TextPrimaryLight`, `TextPrimaryDark`, `BrandPrimary`).
- `Tokens.xaml` — Spacing (`x:Double`), radii (`CornerRadius`), and type scale (`FontSize` + `LineHeight`).
- `Styles.xaml` — Explicit and implicit control styles referencing tokens via `StaticResource` (for static geometry) and `AppThemeBinding` (for light/dark polarity).

```xml
<!-- App.xaml -->
<Application.Resources>
    <ResourceDictionary>
        <ResourceDictionary.MergedDictionaries>
            <ResourceDictionary Source="Resources/Styles/Colors.xaml" />
            <ResourceDictionary Source="Resources/Styles/Tokens.xaml" />
            <ResourceDictionary Source="Resources/Styles/Styles.xaml" />
        </ResourceDictionary.MergedDictionaries>
    </ResourceDictionary>
</Application.Resources>
```

### Light / Dark Theme Switching (`AppThemeBinding`)
```xml
<ContentPage BackgroundColor="{AppThemeBinding Light={StaticResource SurfaceCanvasLight}, Dark={StaticResource SurfaceCanvasDark}}">
    <Border Stroke="{AppThemeBinding Light={StaticResource StrokeDefaultLight}, Dark={StaticResource StrokeDefaultDark}}"
            StrokeThickness="1"
            StrokeShape="RoundRectangle 8"
            Padding="16">
        <VerticalStackLayout Spacing="8">
            <Label Text="Inspection Queue" Style="{StaticResource TitleStyle}" />
            <Label Text="4 pending site visits today"
                   TextColor="{AppThemeBinding Light={StaticResource TextSecondaryLight}, Dark={StaticResource TextSecondaryDark}}" />
        </VerticalStackLayout>
    </Border>
</ContentPage>
```
- Use `{StaticResource}` for geometry/static values (faster load, lower memory); use `{DynamicResource}` only when live palette swapping beyond Light/Dark is required.

### Platform Fidelity: Windows (Fluent) + Android (Material 3)
- Enable Material 3 on Android (`.NET 10+` / `Microsoft.Maui.Controls` 10.0.60+):
  ```xml
  <PropertyGroup>
      <UseMaterial3>true</UseMaterial3>
  </PropertyGroup>
  ```
  Map brand accents inside `Platforms/Android/Resources/values/colors.xml` (`m3_sys_color_*`) while letting Windows render native WinUI 3 Fluent controls and iOS/macOS follow native HIG spacing.
- **Modern MAUI Control Rules:**
  - Always use **`Border`** (never legacy `Frame`) for cards, badges, and rounded surfaces.
  - Always use **`CollectionView`** (never legacy `ListView`) with `EmptyView` for the Empty state.
  - Use **`VerticalStackLayout` / `HorizontalStackLayout`** or a single flat **`Grid`** instead of deeply nested `StackLayout` trees.
  - Annotate **`SemanticProperties.Description`** and **`SemanticProperties.Hint`** for TalkBack / VoiceOver / Narrator screen readers, plus `AutomationId` for UI testing.

---

## 2. Avalonia UI (`.axaml`) — `FluentTheme`, Density & Previewer Design

Sources: Avalonia UI Docs (`https://docs.avaloniaui.net/docs/guides/styles-and-resources/how-to-use-theme-variants` & `FluentTheme`).

### `FluentTheme` + Compact Density + Custom Brand Palette
Avalonia's built-in `FluentTheme` mirrors Fluent 2 natively across Windows, Linux, macOS, and Browser WASM:
```xml
<!-- App.axaml -->
<Application xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             x:Class="MyApp.App"
             RequestedThemeVariant="Default">
    <Application.Styles>
        <FluentTheme DensityStyle="Compact">
            <FluentTheme.Palettes>
                <ColorPaletteResources x:Key="Light"
                                       Accent="#FF0F6CBD"
                                       RegionColor="#FFF5F5F5"
                                       ErrorText="#FFC50F1F" />
                <ColorPaletteResources x:Key="Dark"
                                       Accent="#FF479EF5"
                                       RegionColor="#FF202020"
                                       ErrorText="#FFDC626D" />
            </FluentTheme.Palettes>
        </FluentTheme>
    </Application.Styles>
    <Application.Resources>
        <ResourceDictionary>
            <ResourceDictionary.MergedDictionaries>
                <ResourceInclude Source="avares://MyApp/Themes/ThemeTokens.Avalonia.axaml" />
            </ResourceDictionary.MergedDictionaries>
        </ResourceDictionary>
    </Application.Resources>
</Application>
```
- **`DensityStyle="Compact"`** is ideal for enterprise ERP, financial, and branch kiosk screens; **`Normal`** fits consumer/touch surfaces.
- **Theme-Aware Resources:** Store semantic colors in `<ResourceDictionary.ThemeDictionaries>` (`x:Key="Light"` and `x:Key="Dark"`) and reference them with `{DynamicResource ...}` so toggling `Application.Current.RequestedThemeVariant` updates every window immediately.
- **CSS-Like Selector Styling:** Avalonia `<Style Selector="Button.primary:pointerover">` uses class selectors (`Classes="primary"`) cleanly—define semantic classes (`.primary`, `.subtle`, `.danger`, `.tabular-num`) instead of duplicating inline attributes.
- **Design-Time Previewing:** Always attach `Design.DataContext` (with a lightweight static design ViewModel) so the Visual Studio, VS Code, and JetBrains Rider XAML Previewers render realistic populated data without touching databases or HTTP APIs.

---

## 3. Uno Platform — Cross-Platform WinUI XAML & Hot Design

Sources: Uno Platform Docs (`https://platform.uno/hot-design/` & `https://platform.uno/docs/`).

### Architectural Design Strengths
- **WinUI 3 XAML Single Codebase:** Uses WinUI 3 controls, `{ThemeResource ...}`, `ThemeDictionaries` (`Default`, `Light`, `HighContrast`), and Fluent/Material/Cupertino theme packages (`Uno.Themes.WinUI`) targeting Windows, WebAssembly, macOS, Linux (Skia), iOS, and Android.
- **Uno Hot Design (Runtime Visual Designer):** On `.NET 10+` XAML projects inside Uno Platform Studio, Hot Design transforms the *live running application* into a visual design canvas with Hot Reload write-back, isolated component previews, mock data binding, and MCP/AI agent integration (`Hot Design Agent`).
- **Figma-to-XAML Pipeline:** When clients supply Figma files, Uno's Figma plugin maps Material/Fluent tokens directly into `ResourceDictionary` overrides; keep our `tokens.json` aligned with the same semantic names.
- **Responsive Design Rules:** Use `VisualStateManager` adaptive triggers (`MinWindowWidth="640"` / `"1008"`), `NavigationView` responsive pane modes, and `Uno.Toolkit.UI` `AutoLayout` / `Responsive` extensions so one XAML view scales from mobile `390px` to ultrawide desktop.

---

## 4. Shared XAML Design Invariants (MAUI, Avalonia, Uno & WPF)

1. **Zero Raw Hexes in Views:** Every `Background`, `Foreground`, `BorderBrush`, `Stroke`, and `Fill` in a page/control `.xaml`/`.axaml` must point to a theme/semantic resource key.
2. **Design-Time Mock Data Always Included:** Provide `d:DataContext` (WPF/WinUI/Uno) or `Design.DataContext` (Avalonia) so visual review never shows blank rectangles.
3. **Flatten the Visual Tree:** Prefer one structured `Grid` with explicit `RowSpacing="8"` / `ColumnSpacing="12"` over 4+ nested `StackPanel`/`StackLayout` containers.
4. **Virtualize Long Lists:** Always constrain list/grid heights inside `Grid` `*` rows—never place `ListView`, `CollectionView`, or `DataGrid` inside an outer `ScrollViewer`.
