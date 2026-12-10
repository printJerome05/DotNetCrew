# WPF XAML, MVVM & Rendering Performance Reference

## Table of Contents
1. [WPF MVVM with `CommunityToolkit.Mvvm`](#1-wpf-mvvm-with-communitytoolkitmvvm)
2. [Design-Time `d:DataContext` & Type-Safe XAML DataTemplates](#2-design-time-ddatacontext--type-safe-xaml-datatemplates)
3. [`ResourceDictionary` Architecture (`StaticResource` vs `DynamicResource`)](#3-resourcedictionary-architecture-staticresource-vs-dynamicresource)
4. [UI Virtualization Traps (`ScrollViewer` + `DataGrid` Anti-Pattern)](#4-ui-virtualization-traps-scrollviewer--datagrid-anti-pattern)
5. [`Freezable` Objects, `Dispatcher` Safety & WPF Memory Leak Prevention](#5-freezable-objects-dispatcher-safety--wpf-memory-leak-prevention)

---

## 1. WPF MVVM with `CommunityToolkit.Mvvm`

Keep `.xaml.cs` / `.xaml.vb` code-behind strictly limited to `InitializeComponent()` and purely visual concerns (focus placement, window chrome, animation triggers). Express all state, commands, and validation inside a testable ViewModel:

```csharp
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

public sealed partial class DispatchManifestViewModel(IDispatchService dispatchService) : ObservableValidator
{
    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "Carrier code is required.")]
    [NotifyCanExecuteChangedFor(nameof(PublishManifestCommand))]
    private string _carrierCode = string.Empty;

    public ObservableCollection<ManifestLineItemViewModel> Items { get; } = [];

    private bool CanPublishManifest() => !HasErrors && !string.IsNullOrWhiteSpace(CarrierCode);

    [RelayCommand(CanExecute = nameof(CanPublishManifest), IncludeCancelCommand = true)]
    private async Task PublishManifestAsync(CancellationToken ct)
    {
        ValidateAllProperties();
        if (HasErrors) return;

        await dispatchService.PublishAsync(CarrierCode, Items, ct);
    }
}
```

- **`IncludeCancelCommand = true`:** Automatically generates `PublishManifestCancelCommand` so a XAML Cancel button (`Command="{Binding PublishManifestCancelCommand}"`) cancels the in-flight `CancellationToken` with zero boilerplate!
- **`ObservableValidator` (`INotifyDataErrorInfo`):** Prefer `INotifyDataErrorInfo` over legacy synchronous `IDataErrorInfo` or throwing exceptions in property setters (`ValidatesOnExceptions`).

---

## 2. Design-Time `d:DataContext` & Type-Safe XAML DataTemplates

Always declare `d:DataContext` on every `Window`, `Page`, and `UserControl` so the XAML compiler/editor validates binding property paths at build/design time instead of failing silently with `System.Windows.Data Error: 40` at runtime:

```xml
<UserControl x:Class="Warehouse.Wpf.Views.DispatchManifestView"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
             xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
             xmlns:vm="clr-namespace:Warehouse.Wpf.ViewModels"
             mc:Ignorable="d"
             d:DataContext="{d:DesignInstance Type=vm:DispatchManifestViewModel, IsDesignTimeCreatable=False}"
             d:DesignHeight="600" d:DesignWidth="960">
```

Always type `DataTemplate` declarations explicitly with `DataType="{x:Type vm:ManifestLineItemViewModel}"` so item bindings inside `ItemsControl`, `ListView`, and `TabControl` enjoy full IntelliSense and refactoring safety.

---

## 3. `ResourceDictionary` Architecture (`StaticResource` vs `DynamicResource`)

- **Organize MergedDictionaries Cleanly in `App.xaml`:** Load foundational tokens (`Colors.xaml`, `Typography.xaml`) *before* component styles (`Buttons.xaml`, `Inputs.xaml`, `DataGrid.xaml`) because `StaticResource` resolves top-to-bottom in lexical load order.
- **`StaticResource` by Default:** Resolved once during XAML BAML load—minimal memory and zero change-tracking overhead.
- **`DynamicResource` Strictly for Live Runtime Theme/Accent Switching:** Every `DynamicResource` allocates a runtime listener expression. Reserve it for semantic theme brushes (`{DynamicResource SurfaceBackgroundBrush}`) that genuinely swap between Light/Dark/High-Contrast themes at runtime.
- **Avoid Repeated MergedDictionary Instantiation:** Merging `Styles/Buttons.xaml` inside 40 individual `UserControl` XAML files parses and instantiates 40 duplicate copies of that dictionary! Merge shared dictionaries once at `App.xaml` (or use a `SharedResourceDictionary` implementation).

---

## 4. UI Virtualization Traps (`ScrollViewer` + `DataGrid` Anti-Pattern)

WPF's #1 performance killer is accidentally disabling `VirtualizingStackPanel` on `DataGrid`, `ListView`, `ListBox`, or `TreeView`:

### NEVER Do This (Silent Virtualization Killer)
```xml
<!-- BROKEN: ScrollViewer or StackPanel gives DataGrid infinite vertical height! -->
<!-- WPF instantiates ALL 25,000 DataGridRow visuals simultaneously and freezes for 30s! -->
<ScrollViewer>
    <StackPanel>
        <TextBlock Text="Shipments" />
        <DataGrid ItemsSource="{Binding Shipments}" />
    </StackPanel>
</ScrollViewer>
```

### ALWAYS Constrain Star (`*`) Height via `Grid`
```xml
<Grid>
    <Grid.RowDefinitions>
        <RowDefinition Height="Auto" />
        <RowDefinition Height="*" />
    </Grid.RowDefinitions>

    <TextBlock Grid.Row="0" Text="Shipments" Margin="0,0,0,8" />

    <DataGrid Grid.Row="1"
              ItemsSource="{Binding Shipments}"
              EnableRowVirtualization="True"
              EnableColumnVirtualization="True"
              VirtualizingPanel.IsVirtualizing="True"
              VirtualizingPanel.VirtualizationMode="Recycling"
              VirtualizingPanel.ScrollUnit="Pixel" />
</Grid>
```
*(Also avoid grouping (`CollectionViewSource.GroupDescriptions`) on huge lists without enabling `VirtualizingPanel.IsVirtualizingWhenGrouping="True"` on `.NET Framework 4.8` / `.NET 8+`!)*

---

## 5. `Freezable` Objects, `Dispatcher` Safety & WPF Memory Leak Prevention

1. **Freeze `Freezable` Resources (`PresentationOptions:Freeze="True"`):**
   - `SolidColorBrush`, `LinearGradientBrush`, `Pen`, `Geometry`, and `DrawingImage` inherit `Freezable`. Unfrozen brushes attach per-element change listeners and are bound to the UI `Dispatcher` thread.
   - In XAML resource dictionaries, declare `xmlns:po="http://schemas.microsoft.com/winfx/2006/xaml/presentation/options"` and mark static brushes `po:Freeze="True"` (or call `brush.Freeze()` in C#/VB code). Frozen brushes render faster and can be shared safely across threads!
2. **Thread-Safe `ObservableCollection<T>` Updates:**
   - Either mutate `ObservableCollection<T>` exclusively on the UI thread after `await` (default `DispatcherSynchronizationContext`), or enable `BindingOperations.EnableCollectionSynchronization(Items, _itemsLock)` once on the UI thread when background streams push items continuously.
   - When invoking the UI thread explicitly from background callbacks, prefer `await Application.Current.Dispatcher.InvokeAsync(..., DispatcherPriority.Background, ct)` over synchronous `Dispatcher.Invoke(...)` to avoid shutdown deadlocks.
3. **Eliminate the 3 Classic WPF Memory Leaks:**
   - **Binding to non-`INotifyPropertyChanged` mutable POCOs:** When a XAML `{Binding SomeProp}` binds `OneWay`/`TwoWay` to a class that neither derives from `DependencyObject` nor implements `INotifyPropertyChanged`, WPF creates a global `PropertyDescriptor` subscription rooted by `ValueChangedRecord`—leaking the entire View forever! Either implement `INotifyPropertyChanged` (`ObservableObject`) or set `Mode=OneTime` for immutable DTOs!
   - **Static / Singleton Event Subscriptions:** If a transient `Window` or scoped `ViewModel` subscribes `+=` to an event on a `Singleton` service, the `Singleton` holds the `Window` in memory after close. Unsubscribe in `Closed`/`Unloaded` or use `WeakEventManager<TEventSource, TEventArgs>.AddHandler(...)` (`CommunityToolkit.Mvvm`'s `WeakReferenceMessenger` is even cleaner!).
   - **`DispatcherTimer` Leak:** A running `DispatcherTimer` keeps its target `Window`/`UserControl` rooted in the `Dispatcher` queue forever! Always call `_timer.Stop()` on `Unloaded` / `Closed`.
