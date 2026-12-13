#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace InventoryApp.UI.Theming;

/// <summary>
/// User-selectable theme preference.
/// </summary>
public enum ThemeMode
{
    System,
    Light,
    Dark
}

/// <summary>
/// Layout density mode. WarehouseCompact is the default for high-throughput keyboard clerks.
/// </summary>
public enum DensityMode
{
    WarehouseCompact,
    Standard
}

/// <summary>
/// Semantic control roles applied via Control.Tag or helper extension methods
/// so Designer.cs stays untouched and Designer-safe.
/// </summary>
public enum ControlRole
{
    Default,
    PrimaryAction,
    DangerAction,
    SubtlePanel,
    CardPanel,
    HeaderLabel,
    MutedLabel,
    MonoData,
    KpiValue,
    StatusSuccess,
    StatusWarning,
    StatusDanger
}

/// <summary>
/// Immutable palette mapped directly from design-tokens.json.
/// </summary>
public sealed record ThemePalette(
    bool IsDark,
    Color Canvas,
    Color LayerPrimary,
    Color LayerSecondary,
    Color LayerTertiary,
    Color CommandBar,
    Color StatusBar,
    Color InputBg,
    Color InputDisabledBg,
    Color GridHeaderBg,
    Color GridRowEven,
    Color GridRowOdd,
    Color GridRowHover,
    Color GridRowSelected,
    Color GridRowSelectedInactive,
    Color TextPrimary,
    Color TextSecondary,
    Color TextTertiary,
    Color TextDisabled,
    Color TextOnAccent,
    Color TextOnSelection,
    Color TextLink,
    Color BorderSubtle,
    Color BorderDefault,
    Color BorderStrong,
    Color FocusRing,
    Color GridLine,
    Color AccentDefault,
    Color AccentHover,
    Color AccentPressed,
    Color AccentSubtleFill,
    Color SuccessBg,
    Color SuccessFg,
    Color WarningBg,
    Color WarningFg,
    Color DangerBg,
    Color DangerFg,
    Color ButtonBg,
    Color ButtonHover,
    Color ButtonPressed,
    Color ButtonBorder)
{
    public static ThemePalette Light { get; } = new(
        IsDark: false,
        Canvas: ColorTranslator.FromHtml("#F3F3F3"),
        LayerPrimary: ColorTranslator.FromHtml("#FFFFFF"),
        LayerSecondary: ColorTranslator.FromHtml("#F9F9F9"),
        LayerTertiary: ColorTranslator.FromHtml("#EFEFEF"),
        CommandBar: ColorTranslator.FromHtml("#F6F6F6"),
        StatusBar: ColorTranslator.FromHtml("#EBEBEB"),
        InputBg: ColorTranslator.FromHtml("#FFFFFF"),
        InputDisabledBg: ColorTranslator.FromHtml("#F5F5F5"),
        GridHeaderBg: ColorTranslator.FromHtml("#F4F5F7"),
        GridRowEven: ColorTranslator.FromHtml("#FFFFFF"),
        GridRowOdd: ColorTranslator.FromHtml("#F8F9FA"),
        GridRowHover: ColorTranslator.FromHtml("#EEF4FB"),
        GridRowSelected: ColorTranslator.FromHtml("#CCE4F7"),
        GridRowSelectedInactive: ColorTranslator.FromHtml("#E5E5E5"),
        TextPrimary: ColorTranslator.FromHtml("#1A1A1A"),
        TextSecondary: ColorTranslator.FromHtml("#5C5C5C"),
        TextTertiary: ColorTranslator.FromHtml("#767676"),
        TextDisabled: ColorTranslator.FromHtml("#A0A0A0"),
        TextOnAccent: ColorTranslator.FromHtml("#FFFFFF"),
        TextOnSelection: ColorTranslator.FromHtml("#001A33"),
        TextLink: ColorTranslator.FromHtml("#005FB8"),
        BorderSubtle: ColorTranslator.FromHtml("#E5E5E5"),
        BorderDefault: ColorTranslator.FromHtml("#D1D1D1"),
        BorderStrong: ColorTranslator.FromHtml("#8A8A8A"),
        FocusRing: ColorTranslator.FromHtml("#005FB8"),
        GridLine: ColorTranslator.FromHtml("#E6E8EB"),
        AccentDefault: ColorTranslator.FromHtml("#005FB8"),
        AccentHover: ColorTranslator.FromHtml("#1975C5"),
        AccentPressed: ColorTranslator.FromHtml("#004C94"),
        AccentSubtleFill: ColorTranslator.FromHtml("#EBF3FC"),
        SuccessBg: ColorTranslator.FromHtml("#DFF6DD"),
        SuccessFg: ColorTranslator.FromHtml("#0F5E1A"),
        WarningBg: ColorTranslator.FromHtml("#FFF4CE"),
        WarningFg: ColorTranslator.FromHtml("#7A5200"),
        DangerBg: ColorTranslator.FromHtml("#FDE7E9"),
        DangerFg: ColorTranslator.FromHtml("#A4262C"),
        ButtonBg: ColorTranslator.FromHtml("#FBFBFB"),
        ButtonHover: ColorTranslator.FromHtml("#F3F3F3"),
        ButtonPressed: ColorTranslator.FromHtml("#EAEAEA"),
        ButtonBorder: ColorTranslator.FromHtml("#CFCFCF"));

    public static ThemePalette Dark { get; } = new(
        IsDark: true,
        Canvas: ColorTranslator.FromHtml("#202020"),
        LayerPrimary: ColorTranslator.FromHtml("#2B2B2B"),
        LayerSecondary: ColorTranslator.FromHtml("#262626"),
        LayerTertiary: ColorTranslator.FromHtml("#1C1C1C"),
        CommandBar: ColorTranslator.FromHtml("#252525"),
        StatusBar: ColorTranslator.FromHtml("#1A1A1A"),
        InputBg: ColorTranslator.FromHtml("#2D2D2D"),
        InputDisabledBg: ColorTranslator.FromHtml("#242424"),
        GridHeaderBg: ColorTranslator.FromHtml("#252526"),
        GridRowEven: ColorTranslator.FromHtml("#202020"),
        GridRowOdd: ColorTranslator.FromHtml("#252526"),
        GridRowHover: ColorTranslator.FromHtml("#2E343D"),
        GridRowSelected: ColorTranslator.FromHtml("#1E3A5F"),
        GridRowSelectedInactive: ColorTranslator.FromHtml("#333333"),
        TextPrimary: ColorTranslator.FromHtml("#F3F3F3"),
        TextSecondary: ColorTranslator.FromHtml("#C5C5C5"),
        TextTertiary: ColorTranslator.FromHtml("#9A9A9A"),
        TextDisabled: ColorTranslator.FromHtml("#6D6D6D"),
        TextOnAccent: ColorTranslator.FromHtml("#000000"),
        TextOnSelection: ColorTranslator.FromHtml("#FFFFFF"),
        TextLink: ColorTranslator.FromHtml("#60CDFF"),
        BorderSubtle: ColorTranslator.FromHtml("#333333"),
        BorderDefault: ColorTranslator.FromHtml("#434343"),
        BorderStrong: ColorTranslator.FromHtml("#757575"),
        FocusRing: ColorTranslator.FromHtml("#60CDFF"),
        GridLine: ColorTranslator.FromHtml("#323234"),
        AccentDefault: ColorTranslator.FromHtml("#60CDFF"),
        AccentHover: ColorTranslator.FromHtml("#7DD7FF"),
        AccentPressed: ColorTranslator.FromHtml("#42B8EE"),
        AccentSubtleFill: ColorTranslator.FromHtml("#1B2E40"),
        SuccessBg: ColorTranslator.FromHtml("#1C3522"),
        SuccessFg: ColorTranslator.FromHtml("#6CCB5F"),
        WarningBg: ColorTranslator.FromHtml("#3D3115"),
        WarningFg: ColorTranslator.FromHtml("#FCE100"),
        DangerBg: ColorTranslator.FromHtml("#442024"),
        DangerFg: ColorTranslator.FromHtml("#FF99A4"),
        ButtonBg: ColorTranslator.FromHtml("#323232"),
        ButtonHover: ColorTranslator.FromHtml("#3B3B3B"),
        ButtonPressed: ColorTranslator.FromHtml("#2A2A2A"),
        ButtonBorder: ColorTranslator.FromHtml("#474747"));
}

/// <summary>
/// Density metrics in logical 96-DPI pixels; scale by form.DeviceDpi / 96f at runtime.
/// </summary>
public sealed record DensityMetrics(
    int GridRowHeight,
    int GridHeaderHeight,
    int InputHeight,
    int ButtonHeight,
    int ToolbarHeight,
    int StatusBarHeight,
    int PanelPadding,
    int ControlGap,
    Padding CellPadding)
{
    public static DensityMetrics WarehouseCompact { get; } = new(
        GridRowHeight: 24,
        GridHeaderHeight: 28,
        InputHeight: 26,
        ButtonHeight: 28,
        ToolbarHeight: 34,
        StatusBarHeight: 24,
        PanelPadding: 8,
        ControlGap: 6,
        CellPadding: new Padding(6, 2, 6, 2));

    public static DensityMetrics Standard { get; } = new(
        GridRowHeight: 32,
        GridHeaderHeight: 34,
        InputHeight: 32,
        ButtonHeight: 32,
        ToolbarHeight: 40,
        StatusBarHeight: 28,
        PanelPadding: 12,
        ControlGap: 8,
        CellPadding: new Padding(10, 4, 10, 4));
}

/// <summary>
/// Centralized Windows 11 Fluent & Dark Mode theming helper for .NET 10 WinForms.
/// Safe to invoke from Form.OnLoad / OnHandleCreated without modifying Designer.cs.
/// </summary>
public static class AppTheme
{
    private static readonly object SyncLock = new();
    private static readonly Dictionary<string, Font> FontCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<Control, ControlRole> Roles = new();
    private static readonly List<WeakReference<Form>> TrackedForms = new();

    private static readonly PropertyInfo? DoubleBufferedProp =
        typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);

    private static string? _uiFontFamily;
    private static string? _monoFontFamily;
    private static bool _systemEventsHooked;

    public static ThemeMode Mode { get; private set; } = ThemeMode.System;
    public static DensityMode Density { get; private set; } = DensityMode.WarehouseCompact;

    public static bool IsDark => Mode switch
    {
        ThemeMode.Dark => true,
        ThemeMode.Light => false,
        _ => IsOsDarkModeEnabled()
    };

    public static ThemePalette Current => IsDark ? ThemePalette.Dark : ThemePalette.Light;
    public static DensityMetrics Metrics => Density == DensityMode.WarehouseCompact
        ? DensityMetrics.WarehouseCompact
        : DensityMetrics.Standard;

    public static event EventHandler? ThemeChanged;

    /// <summary>
    /// Call once in Program.cs right after ApplicationConfiguration.Initialize()
    /// and before creating the main Form.
    /// </summary>
    public static void InitializeApplication(ThemeMode initialMode = ThemeMode.System, DensityMode initialDensity = DensityMode.WarehouseCompact)
    {
        Mode = initialMode;
        Density = initialDensity;

        // .NET 9/10 native WinForms ColorMode integration.
        // If your target SDK still tags SetColorMode as experimental, keep the pragma.
#pragma warning disable WFO5001
        Application.SetColorMode(initialMode switch
        {
            ThemeMode.Dark => SystemColorMode.Dark,
            ThemeMode.Light => SystemColorMode.Classic,
            _ => SystemColorMode.System
        });
#pragma warning restore WFO5001

        Application.SetDefaultFont(GetFont(9.0f, FontStyle.Regular));

        if (!_systemEventsHooked)
        {
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            Application.ApplicationExit += (_, _) => DisposeCachedResources();
            _systemEventsHooked = true;
        }
    }

    /// <summary>
    /// Assigns a semantic role to a control in the Form constructor (after InitializeComponent)
    /// without touching .Designer.cs.
    /// </summary>
    public static T WithRole<T>(this T control, ControlRole role) where T : Control
    {
        Roles[control] = role;
        control.Disposed += (_, _) => Roles.Remove(control);
        return control;
    }

    /// <summary>
    /// Switches theme mode across all currently open forms.
    /// </summary>
    public static void SetThemeMode(ThemeMode mode)
    {
        if (Mode == mode) return;
        Mode = mode;
        RefreshTrackedForms();
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>
    /// Switches layout density across all currently open forms.
    /// </summary>
    public static void SetDensityMode(DensityMode density)
    {
        if (Density == density) return;
        Density = density;
        RefreshTrackedForms();
        ThemeChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>
    /// Applies the current Fluent palette, DWM dark chrome, and density metrics to a Form.
    /// Call from Form.OnLoad or Form.OnHandleCreated. No-op inside the Visual Studio Designer.
    /// </summary>
    public static void Apply(Form form)
    {
        if (form is null || form.IsDisposed || IsInDesignMode(form))
        {
            return;
        }

        // Respect Windows High Contrast accessibility themes: never override system contrast colors.
        if (SystemInformation.HighContrast)
        {
            return;
        }

        TrackForm(form);

        var palette = Current;
        var metrics = Metrics;
        float dpiScale = form.DeviceDpi > 0 ? form.DeviceDpi / 96f : 1f;

        form.SuspendLayout();
        try
        {
            form.BackColor = palette.Canvas;
            form.ForeColor = palette.TextPrimary;
            form.Font = GetFont(9.0f, FontStyle.Regular);

            ApplyNativeWindowChrome(form, palette.IsDark);

            foreach (Control child in form.Controls)
            {
                ApplyControlTree(child, palette, metrics, dpiScale);
            }
        }
        finally
        {
            form.ResumeLayout(performLayout: true);
        }
    }

    /// <summary>
    /// Returns a cached shared Font instance to prevent GDI+ handle leaks.
    /// Never dispose fonts returned by this method from individual controls.
    /// </summary>
    public static Font GetFont(float sizePt, FontStyle style = FontStyle.Regular, bool monospace = false)
    {
        string family = monospace ? ResolveMonoFontFamily() : ResolveUiFontFamily();
        string key = $"{family}|{sizePt:0.##}|{(int)style}";

        lock (SyncLock)
        {
            if (!FontCache.TryGetValue(key, out Font? font))
            {
                font = new Font(family, sizePt, style, GraphicsUnit.Point);
                FontCache[key] = font;
            }
            return font;
        }
    }

    private static void ApplyControlTree(Control control, ThemePalette p, DensityMetrics m, float dpiScale)
    {
        Roles.TryGetValue(control, out ControlRole role);

        switch (control)
        {
            case DataGridView dgv:
                StyleDataGridView(dgv, p, m, dpiScale);
                break;

            case ToolStrip strip: // Covers MenuStrip, ToolStrip, StatusStrip
                StyleToolStrip(strip, p, m, dpiScale);
                break;

            case Button btn:
                StyleButton(btn, p, role);
                break;

            case TextBoxBase txt:
                StyleTextInput(txt, p, role);
                break;

            case ComboBox cmb:
                StyleComboBox(cmb, p);
                break;

            case NumericUpDown nud:
                nud.BackColor = nud.Enabled ? p.InputBg : p.InputDisabledBg;
                nud.ForeColor = nud.Enabled ? p.TextPrimary : p.TextDisabled;
                nud.Font = GetFont(9.0f, FontStyle.Regular, monospace: true);
                break;

            case SplitContainer sc:
                sc.BackColor = p.BorderSubtle; // Renders clean 1-4px Fluent splitter line
                sc.Panel1.BackColor = p.Canvas;
                sc.Panel2.BackColor = p.LayerPrimary;
                break;

            case Panel pnl:
                pnl.BackColor = role switch
                {
                    ControlRole.CardPanel => p.LayerPrimary,
                    ControlRole.SubtlePanel => p.LayerSecondary,
                    _ => p.Canvas
                };
                pnl.ForeColor = p.TextPrimary;
                break;

            case GroupBox grp:
                grp.BackColor = p.LayerSecondary;
                grp.ForeColor = p.TextSecondary;
                grp.Font = GetFont(9.0f, FontStyle.Bold);
                break;

            case Label lbl:
                StyleLabel(lbl, p, role);
                break;

            case CheckBox or RadioButton:
                control.BackColor = Color.Transparent;
                control.ForeColor = control.Enabled ? p.TextPrimary : p.TextDisabled;
                break;

            default:
                control.BackColor = p.Canvas;
                control.ForeColor = p.TextPrimary;
                break;
        }

        // Apply dark scrollbars to scrollable native handles when handle exists.
        if (control.IsHandleCreated && (control is TextBoxBase or ListView or TreeView or DataGridView))
        {
            ApplyDarkScrollbars(control.Handle, p.IsDark);
        }

        foreach (Control child in control.Controls)
        {
            ApplyControlTree(child, p, m, dpiScale);
        }
    }

    private static void StyleDataGridView(DataGridView dgv, ThemePalette p, DensityMetrics m, float dpiScale)
    {
        // Enable DoubleBuffered for smooth 60fps high-density scrolling.
        DoubleBufferedProp?.SetValue(dgv, true);

        dgv.BackgroundColor = p.LayerPrimary;
        dgv.GridColor = p.GridLine;
        dgv.BorderStyle = BorderStyle.FixedSingle;
        dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        dgv.RowHeadersVisible = false;
        dgv.EnableHeadersVisualStyles = false; // Required to render Fluent Dark/Light header colors
        dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;

        int rowHeight = Scale(m.GridRowHeight, dpiScale);
        int headerHeight = Scale(m.GridHeaderHeight, dpiScale);

        dgv.RowTemplate.Height = rowHeight;
        dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        dgv.ColumnHeadersHeight = headerHeight;

        dgv.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = p.GridHeaderBg,
            ForeColor = p.TextSecondary,
            SelectionBackColor = p.GridHeaderBg,
            SelectionForeColor = p.TextSecondary,
            Font = GetFont(8.75f, FontStyle.Bold),
            Padding = m.CellPadding,
            Alignment = DataGridViewContentAlignment.MiddleLeft
        };

        dgv.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = p.GridRowEven,
            ForeColor = p.TextPrimary,
            SelectionBackColor = p.GridRowSelected,
            SelectionForeColor = p.TextOnSelection,
            Font = GetFont(9.0f, FontStyle.Regular),
            Padding = m.CellPadding
        };

        dgv.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = p.GridRowOdd,
            ForeColor = p.TextPrimary,
            SelectionBackColor = p.GridRowSelected,
            SelectionForeColor = p.TextOnSelection,
            Font = GetFont(9.0f, FontStyle.Regular),
            Padding = m.CellPadding
        };

        // Update existing materialized rows so live density toggles take effect immediately.
        foreach (DataGridViewRow row in dgv.Rows)
        {
            row.Height = rowHeight;
        }
    }

    private static void StyleButton(Button btn, ThemePalette p, ControlRole role)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.UseVisualStyleBackColor = false;

        switch (role)
        {
            case ControlRole.PrimaryAction:
                btn.BackColor = p.AccentDefault;
                btn.ForeColor = p.TextOnAccent;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = p.AccentDefault;
                btn.FlatAppearance.MouseOverBackColor = p.AccentHover;
                btn.FlatAppearance.MouseDownBackColor = p.AccentPressed;
                btn.Font = GetFont(9.0f, FontStyle.Bold);
                break;

            case ControlRole.DangerAction:
                btn.BackColor = p.DangerBg;
                btn.ForeColor = p.DangerFg;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = p.DangerFg;
                btn.FlatAppearance.MouseOverBackColor = p.DangerBg;
                btn.FlatAppearance.MouseDownBackColor = p.DangerBg;
                btn.Font = GetFont(9.0f, FontStyle.Bold);
                break;

            default:
                btn.BackColor = p.ButtonBg;
                btn.ForeColor = btn.Enabled ? p.TextPrimary : p.TextDisabled;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = p.ButtonBorder;
                btn.FlatAppearance.MouseOverBackColor = p.ButtonHover;
                btn.FlatAppearance.MouseDownBackColor = p.ButtonPressed;
                btn.Font = GetFont(9.0f, FontStyle.Regular);
                break;
        }
    }

    private static void StyleTextInput(TextBoxBase txt, ThemePalette p, ControlRole role)
    {
        txt.BorderStyle = BorderStyle.FixedSingle;
        txt.BackColor = txt.Enabled && !txt.ReadOnly ? p.InputBg : p.InputDisabledBg;
        txt.ForeColor = txt.Enabled ? p.TextPrimary : p.TextDisabled;
        txt.Font = role == ControlRole.MonoData
            ? GetFont(9.0f, FontStyle.Regular, monospace: true)
            : GetFont(9.0f, FontStyle.Regular);
    }

    private static void StyleComboBox(ComboBox cmb, ThemePalette p)
    {
        cmb.FlatStyle = FlatStyle.Flat;
        cmb.BackColor = cmb.Enabled ? p.InputBg : p.InputDisabledBg;
        cmb.ForeColor = cmb.Enabled ? p.TextPrimary : p.TextDisabled;
    }

    private static void StyleLabel(Label lbl, ThemePalette p, ControlRole role)
    {
        lbl.BackColor = Color.Transparent;
        switch (role)
        {
            case ControlRole.HeaderLabel:
                lbl.ForeColor = p.TextPrimary;
                lbl.Font = GetFont(11.0f, FontStyle.Bold);
                break;
            case ControlRole.MutedLabel:
                lbl.ForeColor = p.TextSecondary;
                lbl.Font = GetFont(8.5f, FontStyle.Regular);
                break;
            case ControlRole.MonoData:
                lbl.ForeColor = p.TextPrimary;
                lbl.Font = GetFont(9.0f, FontStyle.Regular, monospace: true);
                break;
            case ControlRole.KpiValue:
                lbl.ForeColor = p.TextPrimary;
                lbl.Font = GetFont(14.0f, FontStyle.Bold, monospace: true);
                break;
            case ControlRole.StatusSuccess:
                lbl.BackColor = p.SuccessBg;
                lbl.ForeColor = p.SuccessFg;
                lbl.Font = GetFont(8.5f, FontStyle.Bold);
                break;
            case ControlRole.StatusWarning:
                lbl.BackColor = p.WarningBg;
                lbl.ForeColor = p.WarningFg;
                lbl.Font = GetFont(8.5f, FontStyle.Bold);
                break;
            case ControlRole.StatusDanger:
                lbl.BackColor = p.DangerBg;
                lbl.ForeColor = p.DangerFg;
                lbl.Font = GetFont(8.5f, FontStyle.Bold);
                break;
            default:
                lbl.ForeColor = lbl.Enabled ? p.TextPrimary : p.TextDisabled;
                break;
        }
    }

    private static void StyleToolStrip(ToolStrip strip, ThemePalette p, DensityMetrics m, float dpiScale)
    {
        strip.Renderer = new FluentToolStripRenderer(p);
        strip.BackColor = strip is StatusStrip ? p.StatusBar : p.CommandBar;
        strip.ForeColor = p.TextPrimary;
        strip.GripStyle = ToolStripGripStyle.Hidden;

        if (strip is StatusStrip)
        {
            strip.Height = Scale(m.StatusBarHeight, dpiScale);
            strip.Font = GetFont(8.25f, FontStyle.Regular);
        }
        else if (strip is not MenuStrip)
        {
            strip.AutoSize = false;
            strip.Height = Scale(m.ToolbarHeight, dpiScale);
        }

        foreach (ToolStripItem item in strip.Items)
        {
            item.ForeColor = p.TextPrimary;
            if (item is ToolStripTextBox tsTxt)
            {
                tsTxt.BackColor = p.InputBg;
                tsTxt.ForeColor = p.TextPrimary;
            }
            else if (item is ToolStripComboBox tsCmb)
            {
                tsCmb.BackColor = p.InputBg;
                tsCmb.ForeColor = p.TextPrimary;
            }
        }
    }

    private static void ApplyNativeWindowChrome(Form form, bool isDark)
    {
        if (!form.IsHandleCreated || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
        {
            return;
        }

        int useDark = isDark ? 1 : 0;
        // Windows 10 20H1+ & Windows 11 (attribute 20); fallback to 19 for 1809-1909.
        if (DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int)) != 0)
        {
            _ = DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref useDark, sizeof(int));
        }

        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000))
        {
            int cornerPref = DWMWCP_ROUND;
            _ = DwmSetWindowAttribute(form.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
        }
    }

    private static void ApplyDarkScrollbars(IntPtr hwnd, bool isDark)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362))
        {
            _ = SetWindowTheme(hwnd, isDark ? "DarkMode_Explorer" : "Explorer", null);
        }
    }

    private static bool IsOsDarkModeEnabled()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            object? value = key?.GetValue("AppsUseLightTheme");
            return value is int i && i == 0;
        }
        catch
        {
            return false;
        }
    }

    private static void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
        {
            if (Mode == ThemeMode.System)
            {
                RefreshTrackedForms();
                ThemeChanged?.Invoke(null, EventArgs.Empty);
            }
        }
    }

    private static void TrackForm(Form form)
    {
        lock (SyncLock)
        {
            for (int i = TrackedForms.Count - 1; i >= 0; i--)
            {
                if (!TrackedForms[i].TryGetTarget(out Form? existing) || existing.IsDisposed)
                {
                    TrackedForms.RemoveAt(i);
                }
                else if (ReferenceEquals(existing, form))
                {
                    return;
                }
            }
            TrackedForms.Add(new WeakReference<Form>(form));
        }
    }

    private static void RefreshTrackedForms()
    {
        List<Form> liveForms = new();
        lock (SyncLock)
        {
            for (int i = TrackedForms.Count - 1; i >= 0; i--)
            {
                if (TrackedForms[i].TryGetTarget(out Form? f) && !f.IsDisposed)
                {
                    liveForms.Add(f);
                }
                else
                {
                    TrackedForms.RemoveAt(i);
                }
            }
        }

        foreach (Form form in liveForms)
        {
            if (form.InvokeRequired)
            {
                form.BeginInvoke(() => Apply(form));
            }
            else
            {
                Apply(form);
            }
        }
    }

    private static string ResolveUiFontFamily()
    {
        if (_uiFontFamily is not null) return _uiFontFamily;
        _uiFontFamily = FontExists("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
        return _uiFontFamily;
    }

    private static string ResolveMonoFontFamily()
    {
        if (_monoFontFamily is not null) return _monoFontFamily;
        _monoFontFamily = FontExists("Cascadia Mono") ? "Cascadia Mono" : "Consolas";
        return _monoFontFamily;
    }

    private static bool FontExists(string name)
    {
        foreach (FontFamily ff in FontFamily.Families)
        {
            if (ff.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static int Scale(int logicalPx, float dpiScale) => (int)Math.Round(logicalPx * dpiScale);

    private static bool IsInDesignMode(Control control)
    {
        if (LicenseManager.UsageMode == LicenseUsageMode.Designtime)
        {
            return true;
        }
        ISite? site = control.Site;
        return site is not null && site.DesignMode;
    }

    private static void DisposeCachedResources()
    {
        if (_systemEventsHooked)
        {
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
            _systemEventsHooked = false;
        }

        lock (SyncLock)
        {
            foreach (Font font in FontCache.Values)
            {
                font.Dispose();
            }
            FontCache.Clear();
        }
    }

    // --- Win32 P/Invoke (Windows 10/11 DWM + Dark Scrollbars) ---
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string? pszSubIdList);
}

/// <summary>
/// Fluent-styled renderer for MenuStrip, ToolStrip, and StatusStrip in both Light and Dark modes.
/// </summary>
public sealed class FluentToolStripRenderer : ToolStripProfessionalRenderer
{
    private readonly ThemePalette _palette;

    public FluentToolStripRenderer(ThemePalette palette)
        : base(new FluentColorTable(palette))
    {
        _palette = palette;
        RoundedEdges = false;
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var pen = new Pen(_palette.BorderSubtle);
        e.Graphics.DrawLine(pen, 0, e.AffectedBounds.Height - 1, e.AffectedBounds.Width, e.AffectedBounds.Height - 1);
    }

    protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
    {
        var rect = new Rectangle(1, 2, e.Item.Width - 2, e.Item.Height - 4);
        if (e.Item.Pressed)
        {
            using var brush = new SolidBrush(_palette.ButtonPressed);
            e.Graphics.FillRectangle(brush, rect);
        }
        else if (e.Item.Selected)
        {
            using var brush = new SolidBrush(_palette.ButtonHover);
            using var pen = new Pen(_palette.BorderSubtle);
            e.Graphics.FillRectangle(brush, rect);
            e.Graphics.DrawRectangle(pen, rect);
        }
    }

    private sealed class FluentColorTable(ThemePalette p) : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => p.LayerPrimary;
        public override Color ImageMarginGradientBegin => p.LayerPrimary;
        public override Color ImageMarginGradientMiddle => p.LayerPrimary;
        public override Color ImageMarginGradientEnd => p.LayerPrimary;
        public override Color MenuBorder => p.BorderDefault;
        public override Color MenuItemBorder => p.AccentDefault;
        public override Color MenuItemSelected => p.AccentSubtleFill;
        public override Color MenuStripGradientBegin => p.CommandBar;
        public override Color MenuStripGradientEnd => p.CommandBar;
        public override Color MenuItemSelectedGradientBegin => p.AccentSubtleFill;
        public override Color MenuItemSelectedGradientEnd => p.AccentSubtleFill;
        public override Color MenuItemPressedGradientBegin => p.ButtonPressed;
        public override Color MenuItemPressedGradientEnd => p.ButtonPressed;
        public override Color ToolStripGradientBegin => p.CommandBar;
        public override Color ToolStripGradientMiddle => p.CommandBar;
        public override Color ToolStripGradientEnd => p.CommandBar;
        public override Color StatusStripGradientBegin => p.StatusBar;
        public override Color StatusStripGradientEnd => p.StatusBar;
        public override Color SeparatorDark => p.BorderSubtle;
        public override Color SeparatorLight => Color.Transparent;
    }
}
