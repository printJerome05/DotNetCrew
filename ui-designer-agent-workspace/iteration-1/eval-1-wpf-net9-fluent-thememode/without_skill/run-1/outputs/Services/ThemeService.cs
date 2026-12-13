using System.ComponentModel;
using System.Windows;
using Microsoft.Win32;

namespace FinancialLedger.Services;

public enum AppThemePreference
{
    System,
    Light,
    Dark
}

public enum DataDensityMode
{
    Compact,
    Standard
}

/// <summary>
/// Manages .NET 9 WPF native Fluent ThemeMode switching, synchronized semantic
/// financial token dictionaries, High Contrast fallbacks, and compact/standard density.
/// </summary>
public sealed class ThemeService : IDisposable
{
    private const string LightTokensUri = "Themes/SemanticTokens.Light.xaml";
    private const string DarkTokensUri = "Themes/SemanticTokens.Dark.xaml";
    private const string HighContrastTokensUri = "Themes/SemanticTokens.HighContrast.xaml";

    private Application? _app;
    private bool _disposed;

    public AppThemePreference CurrentPreference { get; private set; } = AppThemePreference.System;
    public DataDensityMode CurrentDensity { get; private set; } = DataDensityMode.Compact;
    public bool IsEffectiveDark { get; private set; }

    public event EventHandler? ThemeChanged;
    public event EventHandler? DensityChanged;

    public void Initialize(Application app, AppThemePreference initialPreference = AppThemePreference.System)
    {
        _app = app;
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        SetTheme(initialPreference);
        SetDensity(DataDensityMode.Compact);
    }

    public void SetTheme(AppThemePreference preference)
    {
        if (_app is null) return;

        CurrentPreference = preference;

        if (SystemParameters.HighContrast)
        {
            // Respect OS High Contrast: revert to System theme and load system-color token bindings
            _app.ThemeMode = ThemeMode.System;
            IsEffectiveDark = false;
            SwapSemanticTokens(HighContrastTokensUri);
            ThemeChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        _app.ThemeMode = preference switch
        {
            AppThemePreference.Light => ThemeMode.Light,
            AppThemePreference.Dark => ThemeMode.Dark,
            _ => ThemeMode.System
        };

        IsEffectiveDark = preference switch
        {
            AppThemePreference.Dark => true,
            AppThemePreference.Light => false,
            _ => ReadWindowsAppsUseDarkTheme()
        };

        SwapSemanticTokens(IsEffectiveDark ? DarkTokensUri : LightTokensUri);
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void CycleTheme()
    {
        var next = CurrentPreference switch
        {
            AppThemePreference.System => AppThemePreference.Light,
            AppThemePreference.Light => AppThemePreference.Dark,
            _ => AppThemePreference.System
        };
        SetTheme(next);
    }

    public void SetDensity(DataDensityMode density)
    {
        if (_app is null) return;

        CurrentDensity = density;

        bool compact = density == DataDensityMode.Compact;
        var res = _app.Resources;

        res["LedgerRowHeight"] = compact ? 28.0 : 36.0;
        res["LedgerHeaderHeight"] = compact ? 30.0 : 38.0;
        res["LedgerCellPadding"] = compact ? new Thickness(8, 2, 8, 2) : new Thickness(12, 6, 12, 6);
        res["CompactInputHeight"] = compact ? 28.0 : 34.0;
        res["CompactInputPadding"] = compact ? new Thickness(8, 3, 8, 3) : new Thickness(10, 6, 10, 6);
        res["CompactButtonPadding"] = compact ? new Thickness(10, 4, 10, 4) : new Thickness(14, 7, 14, 7);
        res["CompactCardPadding"] = compact ? new Thickness(12) : new Thickness(16);
        res["CompactSectionSpacing"] = compact ? new Thickness(0, 0, 0, 8) : new Thickness(0, 0, 0, 14);
        res["LedgerFontSize"] = compact ? 12.0 : 13.5;

        DensityChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SwapSemanticTokens(string relativeUri)
    {
        if (_app is null) return;

        var merged = _app.Resources.MergedDictionaries;
        var existing = merged.FirstOrDefault(d =>
            d.Source is not null &&
            d.Source.OriginalString.Contains("SemanticTokens.", StringComparison.OrdinalIgnoreCase));

        var replacement = new ResourceDictionary
        {
            Source = new Uri(relativeUri, UriKind.Relative)
        };

        if (existing is not null)
        {
            int index = merged.IndexOf(existing);
            merged[index] = replacement;
        }
        else
        {
            merged.Insert(0, replacement);
        }
    }

    private static bool ReadWindowsAppsUseDarkTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int value)
            {
                return value == 0;
            }
        }
        catch
        {
            // Fallback gracefully to light theme if registry read is restricted
        }

        return false;
    }

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
        {
            _app?.Dispatcher.BeginInvoke(() => SetTheme(CurrentPreference));
        }
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General && CurrentPreference == AppThemePreference.System)
        {
            _app?.Dispatcher.BeginInvoke(() => SetTheme(AppThemePreference.System));
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }
}
