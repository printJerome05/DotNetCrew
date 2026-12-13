// Companion WinForms (.NET 10) Theme Applicator for generated AppTheme.cs.
// Keep AppTheme.cs untouched so Convert-DesignTokens.ps1 can re-generate it cleanly from tokens.json.
// Usage: Call AppThemeApplicator.Apply(this, DensityMode.Compact) AFTER InitializeComponent() (never inside *.Designer.cs).

#nullable enable

using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace InventoryApp.UI.Theming
{
    public enum DensityMode
    {
        Compact,
        Standard
    }

    public enum InventoryStockStatus
    {
        InStock,
        LowStock,
        OutOfStock,
        OnOrder
    }

    /// <summary>
    /// Applies Fluent 2 semantic tokens from <see cref="AppTheme"/> to .NET 10 WinForms controls
    /// while preserving Visual Studio Designer purity, Windows High Contrast, and GDI+ handle safety.
    /// </summary>
    public static class AppThemeApplicator
    {
        private static readonly PropertyInfo? DoubleBufferedProperty =
            typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);

        // Cached process-lifetime GDI+ Font handles. Never allocate new Font(...) in OnPaint or CellFormatting.
        private static readonly string ResolvedUiFontFamily = ResolveInstalledFont(AppTheme.DefaultFontFamily, "Segoe UI");
        private static readonly string ResolvedMonoFontFamily = ResolveInstalledFont("Cascadia Code", "Consolas");

        public static Font CaptionFont { get; } = new Font(ResolvedUiFontFamily, 8.5f, FontStyle.Regular);
        public static Font BodyFont { get; } = new Font(ResolvedUiFontFamily, 9.5f, FontStyle.Regular);
        public static Font BodyStrongFont { get; } = new Font(ResolvedUiFontFamily, 9.5f, FontStyle.Bold);
        public static Font SubtitleFont { get; } = new Font(ResolvedUiFontFamily, 12.0f, FontStyle.Bold);
        public static Font TitleFont { get; } = new Font(ResolvedUiFontFamily, 16.0f, FontStyle.Bold);
        public static Font MonoTabularFont { get; } = new Font(ResolvedMonoFontFamily, 9.0f, FontStyle.Regular);
        public static Font MonoTabularStrongFont { get; } = new Font(ResolvedMonoFontFamily, 9.0f, FontStyle.Bold);

        // High-contrast fallback palette aligned to Windows SystemColors when SystemInformation.HighContrast is active.
        private static ThemePalette HighContrastPalette => new ThemePalette(
            colorBrandBackground: SystemColors.Highlight,
            colorBrandBackgroundHover: SystemColors.Highlight,
            colorBrandBackgroundPressed: SystemColors.Highlight,
            colorBrandForeground1: SystemColors.HighlightText,
            colorGridHeaderBackground: SystemColors.Window,
            colorGridRowAlternating: SystemColors.Window,
            colorGridRowSelectedBackground: SystemColors.Highlight,
            colorGridRowSelectedForeground: SystemColors.HighlightText,
            colorNeutralBackground1: SystemColors.Window,
            colorNeutralBackground2: SystemColors.Window,
            colorNeutralBackground3: SystemColors.Window,
            colorNeutralBackgroundElevated: SystemColors.Window,
            colorNeutralForeground1: SystemColors.WindowText,
            colorNeutralForeground2: SystemColors.WindowText,
            colorNeutralForegroundDisabled: SystemColors.GrayText,
            colorNeutralForegroundOnBrand: SystemColors.HighlightText,
            colorNeutralStroke1: SystemColors.WindowFrame,
            colorNeutralStroke2: SystemColors.WindowFrame,
            colorStatusDangerBackground: SystemColors.Window,
            colorStatusDangerForeground: SystemColors.WindowText,
            colorStatusInfoBackground: SystemColors.Window,
            colorStatusInfoForeground: SystemColors.WindowText,
            colorStatusSuccessBackground: SystemColors.Window,
            colorStatusSuccessForeground: SystemColors.WindowText,
            colorStatusWarningBackground: SystemColors.Window,
            colorStatusWarningForeground: SystemColors.WindowText,
            colorStrokeFocus2: SystemColors.Highlight);

        /// <summary>
        /// Resolves the active semantic palette using .NET 10's native Application.IsDarkModeEnabled
        /// and Windows High Contrast detection.
        /// </summary>
        public static ThemePalette ResolvePalette()
        {
            if (SystemInformation.HighContrast)
            {
                return HighContrastPalette;
            }

            // .NET 10 native WinForms dark mode state (after Application.SetColorMode in Program.cs).
            return Application.IsDarkModeEnabled ? AppTheme.Dark : AppTheme.Light;
        }

        /// <summary>
        /// Applies the resolved Fluent 2 palette and density rhythm to a form and its entire control tree.
        /// Call AFTER InitializeComponent() in the constructor or OnLoad—never inside *.Designer.cs.
        /// </summary>
        public static void Apply(Form form, DensityMode density = DensityMode.Compact)
        {
            ArgumentNullException.ThrowIfNull(form);

            ThemePalette palette = ResolvePalette();

            form.SuspendLayout();
            try
            {
                // Never trap warehouse clerks inside an invalid input on focus change.
                form.AutoValidate = AutoValidate.EnableAllowFocusChange;
                form.BackColor = palette.ColorNeutralBackground1;
                form.ForeColor = palette.ColorNeutralForeground1;
                form.Font = BodyFont;

                foreach (Control child in form.Controls)
                {
                    ApplyControlRecursive(child, palette, density);
                }
            }
            finally
            {
                form.ResumeLayout(performLayout: true);
            }
        }

        /// <summary>
        /// Maps a stock status to semantic foreground/background colors inside a DataGridView cell
        /// without allocating GDI+ objects. Always pair with an explicit text label/glyph.
        /// </summary>
        public static void ApplyStatusCellStyle(DataGridViewCellStyle cellStyle, InventoryStockStatus status, ThemePalette? palette = null)
        {
            ArgumentNullException.ThrowIfNull(cellStyle);
            ThemePalette p = palette ?? ResolvePalette();

            (Color bg, Color fg) = status switch
            {
                InventoryStockStatus.InStock => (p.ColorStatusSuccessBackground, p.ColorStatusSuccessForeground),
                InventoryStockStatus.LowStock => (p.ColorStatusWarningBackground, p.ColorStatusWarningForeground),
                InventoryStockStatus.OutOfStock => (p.ColorStatusDangerBackground, p.ColorStatusDangerForeground),
                InventoryStockStatus.OnOrder => (p.ColorStatusInfoBackground, p.ColorStatusInfoForeground),
                _ => (p.ColorNeutralBackground2, p.ColorNeutralForeground1)
            };

            cellStyle.BackColor = bg;
            cellStyle.ForeColor = fg;
            cellStyle.Font = BodyStrongFont;
        }

        private static void ApplyControlRecursive(Control control, ThemePalette palette, DensityMode density)
        {
            string role = (control.Tag as string)?.Trim().ToLowerInvariant() ?? string.Empty;

            switch (control)
            {
                case DataGridView grid:
                    StyleDataGridView(grid, palette, density);
                    break;

                case Button button:
                    StyleButton(button, palette, role, density);
                    break;

                case TextBoxBase textBox:
                    StyleTextBox(textBox, palette, role);
                    break;

                case ComboBox comboBox:
                    comboBox.BackColor = palette.ColorNeutralBackground1;
                    comboBox.ForeColor = palette.ColorNeutralForeground1;
                    comboBox.FlatStyle = FlatStyle.Flat;
                    comboBox.Font = BodyFont;
                    break;

                case NumericUpDown numeric:
                    numeric.BackColor = palette.ColorNeutralBackground1;
                    numeric.ForeColor = palette.ColorNeutralForeground1;
                    numeric.Font = MonoTabularFont;
                    break;

                case StatusStrip statusStrip:
                    StyleToolStrip(statusStrip, palette);
                    break;

                case ToolStrip toolStrip:
                    StyleToolStrip(toolStrip, palette);
                    break;

                case SplitContainer split:
                    split.BackColor = palette.ColorNeutralStroke2;
                    split.Panel1.BackColor = role == "nav-shell"
                        ? palette.ColorNeutralBackground2
                        : palette.ColorNeutralBackground1;
                    split.Panel2.BackColor = palette.ColorNeutralBackground1;
                    break;

                case Panel panel:
                    StylePanel(panel, palette, role, density);
                    break;

                case Label label:
                    StyleLabel(label, palette, role);
                    break;

                default:
                    control.ForeColor = palette.ColorNeutralForeground1;
                    break;
            }

            foreach (Control child in control.Controls)
            {
                ApplyControlRecursive(child, palette, density);
            }
        }

        private static void StylePanel(Panel panel, ThemePalette palette, string role, DensityMode density)
        {
            int pad = density == DensityMode.Compact ? AppTheme.SpacingM : AppTheme.SpacingL;

            switch (role)
            {
                case "nav-rail":
                case "surface-secondary":
                case "inspector-pane":
                    panel.BackColor = palette.ColorNeutralBackground2;
                    panel.ForeColor = palette.ColorNeutralForeground1;
                    break;

                case "divider":
                    panel.BackColor = palette.ColorNeutralStroke2;
                    panel.Height = 1;
                    break;

                case "banner-danger":
                    panel.BackColor = palette.ColorStatusDangerBackground;
                    panel.ForeColor = palette.ColorStatusDangerForeground;
                    panel.Padding = new Padding(AppTheme.SpacingM, AppTheme.SpacingS, AppTheme.SpacingM, AppTheme.SpacingS);
                    break;

                case "banner-warning":
                    panel.BackColor = palette.ColorStatusWarningBackground;
                    panel.ForeColor = palette.ColorStatusWarningForeground;
                    panel.Padding = new Padding(AppTheme.SpacingM, AppTheme.SpacingS, AppTheme.SpacingM, AppTheme.SpacingS);
                    break;

                case "banner-success":
                    panel.BackColor = palette.ColorStatusSuccessBackground;
                    panel.ForeColor = palette.ColorStatusSuccessForeground;
                    panel.Padding = new Padding(AppTheme.SpacingM, AppTheme.SpacingS, AppTheme.SpacingM, AppTheme.SpacingS);
                    break;

                case "workspace-card":
                    panel.BackColor = palette.ColorNeutralBackground1;
                    panel.ForeColor = palette.ColorNeutralForeground1;
                    panel.Padding = new Padding(pad);
                    break;

                default:
                    panel.BackColor = palette.ColorNeutralBackground1;
                    panel.ForeColor = palette.ColorNeutralForeground1;
                    break;
            }
        }

        private static void StyleLabel(Label label, ThemePalette palette, string role)
        {
            switch (role)
            {
                case "title":
                    label.Font = TitleFont;
                    label.ForeColor = palette.ColorNeutralForeground1;
                    break;

                case "subtitle":
                    label.Font = SubtitleFont;
                    label.ForeColor = palette.ColorNeutralForeground1;
                    break;

                case "section-heading":
                case "body-strong":
                    label.Font = BodyStrongFont;
                    label.ForeColor = palette.ColorNeutralForeground1;
                    break;

                case "caption":
                case "field-label":
                case "helper":
                    label.Font = CaptionFont;
                    label.ForeColor = palette.ColorNeutralForeground2;
                    break;

                case "tabular":
                    label.Font = MonoTabularStrongFont;
                    label.ForeColor = palette.ColorNeutralForeground1;
                    break;

                case "danger-text":
                    label.Font = BodyStrongFont;
                    label.ForeColor = palette.ColorStatusDangerForeground;
                    break;

                default:
                    label.Font = BodyFont;
                    label.ForeColor = palette.ColorNeutralForeground1;
                    break;
            }
        }

        private static void StyleButton(Button button, ThemePalette palette, string role, DensityMode density)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.Font = BodyStrongFont;
            button.MinimumSize = new Size(0, density == DensityMode.Compact ? 28 : 32);
            button.Padding = new Padding(AppTheme.SpacingM, 0, AppTheme.SpacingM, 0);

            switch (role)
            {
                case "primary":
                    button.BackColor = palette.ColorBrandBackground;
                    button.ForeColor = palette.ColorNeutralForegroundOnBrand;
                    button.FlatAppearance.BorderSize = 1;
                    button.FlatAppearance.BorderColor = palette.ColorBrandBackground;
                    button.FlatAppearance.MouseOverBackColor = palette.ColorBrandBackgroundHover;
                    button.FlatAppearance.MouseDownBackColor = palette.ColorBrandBackgroundPressed;
                    break;

                case "danger":
                    button.BackColor = palette.ColorStatusDangerBackground;
                    button.ForeColor = palette.ColorStatusDangerForeground;
                    button.FlatAppearance.BorderSize = 1;
                    button.FlatAppearance.BorderColor = palette.ColorStatusDangerForeground;
                    button.FlatAppearance.MouseOverBackColor = palette.ColorStatusDangerBackground;
                    button.FlatAppearance.MouseDownBackColor = palette.ColorStatusDangerBackground;
                    break;

                case "nav-item":
                    button.BackColor = palette.ColorNeutralBackground2;
                    button.ForeColor = palette.ColorNeutralForeground1;
                    button.Font = BodyFont;
                    button.TextAlign = ContentAlignment.MiddleLeft;
                    button.FlatAppearance.BorderSize = 0;
                    button.FlatAppearance.MouseOverBackColor = palette.ColorNeutralBackground3;
                    button.FlatAppearance.MouseDownBackColor = palette.ColorNeutralBackground1;
                    break;

                case "nav-item-active":
                    button.BackColor = palette.ColorNeutralBackground1;
                    button.ForeColor = palette.ColorNeutralForeground1;
                    button.Font = BodyStrongFont;
                    button.TextAlign = ContentAlignment.MiddleLeft;
                    button.FlatAppearance.BorderSize = 1;
                    button.FlatAppearance.BorderColor = palette.ColorNeutralStroke2;
                    button.FlatAppearance.MouseOverBackColor = palette.ColorNeutralBackground1;
                    break;

                default:
                    button.BackColor = palette.ColorNeutralBackground1;
                    button.ForeColor = palette.ColorNeutralForeground1;
                    button.FlatAppearance.BorderSize = 1;
                    button.FlatAppearance.BorderColor = palette.ColorNeutralStroke1;
                    button.FlatAppearance.MouseOverBackColor = palette.ColorNeutralBackground2;
                    button.FlatAppearance.MouseDownBackColor = palette.ColorNeutralBackground3;
                    break;
            }
        }

        private static void StyleTextBox(TextBoxBase textBox, ThemePalette palette, string role)
        {
            textBox.BackColor = textBox.ReadOnly
                ? palette.ColorNeutralBackground2
                : palette.ColorNeutralBackground1;
            textBox.ForeColor = palette.ColorNeutralForeground1;
            textBox.BorderStyle = BorderStyle.FixedSingle;
            textBox.Font = role is "tabular" or "barcode-scan" ? MonoTabularFont : BodyFont;
        }

        private static void StyleDataGridView(DataGridView grid, ThemePalette palette, DensityMode density)
        {
            // Eliminate flicker during rapid warehouse barcode scan updates.
            DoubleBufferedProperty?.SetValue(grid, true);

            int rowHeight = density == DensityMode.Compact ? 30 : 36;
            int headerHeight = density == DensityMode.Compact ? 32 : 36;

            grid.BackgroundColor = palette.ColorNeutralBackground1;
            grid.GridColor = palette.ColorNeutralStroke2;
            grid.BorderStyle = BorderStyle.None;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
            grid.RowHeadersVisible = false;
            grid.EnableHeadersVisualStyles = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = headerHeight;
            grid.RowTemplate.Height = rowHeight;

            grid.ColumnHeadersDefaultCellStyle.BackColor = palette.ColorGridHeaderBackground;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = palette.ColorNeutralForeground2;
            grid.ColumnHeadersDefaultCellStyle.Font = CaptionFont;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = palette.ColorGridHeaderBackground;
            grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = palette.ColorNeutralForeground2;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(AppTheme.SpacingS, 0, AppTheme.SpacingS, 0);

            grid.DefaultCellStyle.BackColor = palette.ColorNeutralBackground1;
            grid.DefaultCellStyle.ForeColor = palette.ColorNeutralForeground1;
            grid.DefaultCellStyle.SelectionBackColor = palette.ColorGridRowSelectedBackground;
            grid.DefaultCellStyle.SelectionForeColor = palette.ColorGridRowSelectedForeground;
            grid.DefaultCellStyle.Font = BodyFont;
            grid.DefaultCellStyle.Padding = new Padding(AppTheme.SpacingS, 0, AppTheme.SpacingS, 0);

            grid.AlternatingRowsDefaultCellStyle.BackColor = palette.ColorGridRowAlternating;
            grid.AlternatingRowsDefaultCellStyle.ForeColor = palette.ColorNeutralForeground1;
            grid.AlternatingRowsDefaultCellStyle.SelectionBackColor = palette.ColorGridRowSelectedBackground;
            grid.AlternatingRowsDefaultCellStyle.SelectionForeColor = palette.ColorGridRowSelectedForeground;

            foreach (DataGridViewColumn col in grid.Columns)
            {
                string colTag = (col.Tag as string)?.Trim().ToLowerInvariant() ?? string.Empty;
                if (colTag == "tabular-right")
                {
                    col.DefaultCellStyle.Font = MonoTabularFont;
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
                    col.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                }
                else if (colTag == "tabular-left")
                {
                    col.DefaultCellStyle.Font = MonoTabularFont;
                    col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                }
            }
        }

        private static void StyleToolStrip(ToolStrip strip, ThemePalette palette)
        {
            strip.BackColor = palette.ColorNeutralBackground2;
            strip.ForeColor = palette.ColorNeutralForeground2;
            strip.Font = CaptionFont;
            strip.GripStyle = ToolStripGripStyle.Hidden;
            strip.Renderer = new ToolStripProfessionalRenderer(new FluentToolStripColorTable(palette));

            foreach (ToolStripItem item in strip.Items)
            {
                item.ForeColor = palette.ColorNeutralForeground2;
            }
        }

        private static string ResolveInstalledFont(string preferred, string fallback)
        {
            using var testFont = new Font(preferred, 9.5f, FontStyle.Regular);
            return string.Equals(testFont.Name, preferred, StringComparison.OrdinalIgnoreCase)
                ? preferred
                : fallback;
        }

        private sealed class FluentToolStripColorTable : ProfessionalColorTable
        {
            private readonly ThemePalette _palette;

            public FluentToolStripColorTable(ThemePalette palette)
            {
                _palette = palette;
                UseSystemColors = false;
            }

            public override Color ToolStripBorder => _palette.ColorNeutralStroke2;
            public override Color ToolStripGradientBegin => _palette.ColorNeutralBackground2;
            public override Color ToolStripGradientMiddle => _palette.ColorNeutralBackground2;
            public override Color ToolStripGradientEnd => _palette.ColorNeutralBackground2;
            public override Color StatusStripGradientBegin => _palette.ColorNeutralBackground2;
            public override Color StatusStripGradientEnd => _palette.ColorNeutralBackground2;
            public override Color MenuStripGradientBegin => _palette.ColorNeutralBackground2;
            public override Color MenuStripGradientEnd => _palette.ColorNeutralBackground2;
            public override Color ButtonSelectedHighlight => _palette.ColorGridRowSelectedBackground;
            public override Color ButtonSelectedBorder => _palette.ColorBrandBackground;
            public override Color SeparatorDark => _palette.ColorNeutralStroke2;
            public override Color SeparatorLight => _palette.ColorNeutralBackground2;
        }
    }
}
