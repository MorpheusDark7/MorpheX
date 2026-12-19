using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Serilog;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Application = System.Windows.Application;
using Color = System.Windows.Media.Color;

namespace MorpheX.Services;

/// <summary>
/// Manages full Light & Dark theme support (including Windows "System Default" tracking),
/// dynamic system accent adaptation, color variants, and automated WCAG contrast foreground protection.
/// </summary>
public static class ThemeService
{
    private static bool _initialized;
    internal static bool IsLight { get; private set; }

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        ApplyTheme();

        // Listen for Windows theme and colorization preference changes
        SystemEvents.UserPreferenceChanged += (sender, args) =>
        {
            if (args.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
            {
                Application.Current?.Dispatcher.InvokeAsync(() => ApplyTheme());
            }
        };
    }

    /// <summary>
    /// Applies the specified theme ("System", "Dark", or "Light").
    /// If not specified, reads from AppSettings.Appearance.Theme.
    /// </summary>
    public static void ApplyTheme(string? themeMode = null)
    {
        try
        {
            var app = Application.Current;
            if (app == null) return;

            string mode = themeMode ?? GetConfiguredThemeMode();

            // Determine effective theme (Light vs Dark)
            ApplicationTheme effectiveTheme;
            if (string.Equals(mode, "Light", StringComparison.OrdinalIgnoreCase))
            {
                effectiveTheme = ApplicationTheme.Light;
            }
            else if (string.Equals(mode, "Dark", StringComparison.OrdinalIgnoreCase))
            {
                effectiveTheme = ApplicationTheme.Dark;
            }
            else
            {
                // "System" default: track Windows OS preference
                var sysTheme = ApplicationThemeManager.GetSystemTheme();
                effectiveTheme = (sysTheme == SystemTheme.Light)
                    ? ApplicationTheme.Light
                    : ApplicationTheme.Dark;
            }

            try
            {
                // WPF selects the first window (often a tray widget). WPF UI also
                // paints that window's composition target when applying a theme.
                if (app.MainWindow is not MainWindow)
                    app.MainWindow = null;

                var backdrop = app.MainWindow is MainWindow ? WindowBackdropType.Mica : WindowBackdropType.None;
                ApplicationThemeManager.Apply(effectiveTheme, backdrop, updateAccent: false);
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Wpf.Ui ApplicationThemeManager.Apply fallback");
            }

            // Apply status bar & pill brushes tailored for theme mode
            bool isLight = IsLight = effectiveTheme == ApplicationTheme.Light;
            // A single static gradient lives behind the shell. Desktop widget
            // windows keep their independent transparent composition targets.
            var shell = new LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(1, .85),
                GradientStops =
                {
                    new GradientStop(isLight ? Color.FromRgb(210, 234, 245) : Color.FromRgb(15, 36, 52), 0),
                    new GradientStop(isLight ? Color.FromRgb(225, 230, 246) : Color.FromRgb(20, 24, 41), .46),
                    new GradientStop(isLight ? Color.FromRgb(235, 222, 245) : Color.FromRgb(39, 26, 55), 1)
                }
            };
            shell.Freeze();
            UpdateResource("MxShellBrush", SystemParameters.HighContrast ? System.Windows.SystemColors.WindowBrush : shell);
            UpdateResource("MxPageBrush", new SolidColorBrush(isLight ? Color.FromArgb(83, 255, 255, 255) : Color.FromArgb(43, 46, 54, 74)));
            UpdateResource("MxToolbarBrush", new SolidColorBrush(isLight ? Color.FromRgb(241, 245, 252) : Color.FromRgb(34, 40, 60)));
            UpdateResource("MxSecondaryBrush", new SolidColorBrush(isLight ? Color.FromRgb(80, 85, 94) : Color.FromRgb(198, 201, 207)));
            UpdateResource("MxStatusBarBrush", new SolidColorBrush(isLight ? Color.FromRgb(245, 245, 247) : Color.FromRgb(15, 15, 15)));
            UpdateResource("MxStatusBarBorderBrush", new SolidColorBrush(isLight ? Color.FromRgb(226, 232, 240) : Color.FromRgb(28, 28, 30)));
            UpdateResource("MxPillBackgroundBrush", new SolidColorBrush(isLight ? Color.FromRgb(237, 240, 243) : Color.FromRgb(28, 28, 30)));
            UpdateResource("MxPillBorderBrush", new SolidColorBrush(isLight ? Color.FromRgb(209, 213, 219) : Color.FromRgb(44, 44, 46)));

            // Apply system accent & contrast-aware variants
            ApplySystemThemeAndAccent(effectiveTheme);

            // Re-assert transparent backgrounds on all active widgets so DWM/theme changes never introduce dark boxes
            if (app is App mxApp && mxApp.WidgetService != null)
            {
                mxApp.WidgetService.RefreshTheme();
            }

            Log.Information("Applied app theme: {Mode} (Effective: {Effective})", mode, effectiveTheme);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to apply app theme");
        }
    }

    private static string GetConfiguredThemeMode()
    {
        try
        {
            if (Application.Current is App app && app.SettingsService?.Settings?.Appearance != null)
            {
                return app.SettingsService.Settings.Appearance.Theme;
            }
        }
        catch { }

        return "System";
    }

    public static void ApplySystemThemeAndAccent(ApplicationTheme currentTheme = ApplicationTheme.Dark)
    {
        try
        {
            var app = Application.Current;
            if (app == null) return;

            // 1. Detect current Windows accent color (e.g., Razer green, slate blue, purple)
            Color accentColor;
            try
            {
                accentColor = ApplicationAccentColorManager.GetColorizationColor();
                if (accentColor.A == 0 || (accentColor.R == 0 && accentColor.G == 0 && accentColor.B == 0))
                {
                    accentColor = Color.FromRgb(56, 189, 248); // Fallback: Sky blue (#38BDF8)
                }
            }
            catch
            {
                accentColor = Color.FromRgb(56, 189, 248);
            }

            // 2. Propagate to Wpf.Ui palette so native controls adapt
            try
            {
                ApplicationAccentColorManager.Apply(accentColor, currentTheme, false);
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Wpf.Ui accent application fallback");
            }

            // 3. Light/Dark & Opacity Variants
            var accentLight = Blend(accentColor, Colors.White, 0.35);
            var accentDark = Blend(accentColor, Colors.Black, 0.30);
            var accentSubtle = Color.FromArgb(38, accentColor.R, accentColor.G, accentColor.B);  // ~15% opacity
            var accentHover = Color.FromArgb(64, accentColor.R, accentColor.G, accentColor.B);   // ~25% opacity
            var accentBorder = Color.FromArgb(90, accentColor.R, accentColor.G, accentColor.B);  // ~35% opacity

            // 4. Foreground Color Protection (Contrast Checking)
            // WCAG relative luminance: 0.299*R + 0.587*G + 0.114*B
            double luminance = (0.299 * accentColor.R + 0.587 * accentColor.G + 0.114 * accentColor.B) / 255.0;
            Color textOnAccent = luminance > 0.55
                ? Color.FromRgb(15, 23, 42) // Dark Charcoal/Slate for bright accents (Razer green, yellow, cyan)
                : Colors.White;             // Crisp White for deeper accents (slate blue, purple, crimson)

            // 5. Update Application Resources dynamically
            // Primary action labels use white in both themes. Limit the relative
            // luminance of bright Windows accent colors to maintain contrast.
            var action = Color.FromRgb(accentColor.R, accentColor.G, accentColor.B);
            while (.2126 * action.ScR + .7152 * action.ScG + .0722 * action.ScB > .18)
                action = Blend(action, Colors.Black, .08);
            UpdateResource("MxActionBrush", new SolidColorBrush(action));
            UpdateResource("MxAccentColor", accentColor);
            UpdateResource("MxAccentBrush", new SolidColorBrush(accentColor));
            UpdateResource("MxAccentLightBrush", new SolidColorBrush(accentLight));
            UpdateResource("MxAccentDarkBrush", new SolidColorBrush(accentDark));
            UpdateResource("MxAccentSubtleBrush", new SolidColorBrush(accentSubtle));
            UpdateResource("MxAccentHoverBrush", new SolidColorBrush(accentHover));
            UpdateResource("MxAccentBorderBrush", new SolidColorBrush(accentBorder));
            UpdateResource("MxAccentForegroundBrush", new SolidColorBrush(textOnAccent));

            // Synchronize Wpf.Ui primary button foreground brushes to ensure contrast protection
            UpdateResource("AccentButtonForeground", new SolidColorBrush(textOnAccent));
            UpdateResource("TextOnAccentFillColorPrimaryBrush", new SolidColorBrush(textOnAccent));
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to apply dynamic system accent");
        }
    }

    private static void UpdateResource(string key, object value)
    {
        if (Application.Current != null)
        {
            Application.Current.Resources[key] = value;
        }
    }

    private static Color Blend(Color c, Color target, double factor)
    {
        factor = Math.Clamp(factor, 0.0, 1.0);
        byte r = (byte)(c.R + (target.R - c.R) * factor);
        byte g = (byte)(c.G + (target.G - c.G) * factor);
        byte b = (byte)(c.B + (target.B - c.B) * factor);
        return Color.FromArgb(c.A, r, g, b);
    }
}
