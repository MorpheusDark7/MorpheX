using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MorpheX.Core.Configuration;
using System.Globalization;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace MorpheX.Widgets;

public static class WidgetStyles
{
    internal static bool ParseColor(string? value, out Color color)
    {
        color = default;
        if (value is not { Length: 7 } || value[0] != '#' ||
            !uint.TryParse(value.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb)) return false;
        color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }

    internal static bool ShowPanel(WidgetSettings w, WidgetKind kind) => kind switch
    {
        WidgetKind.Clock => w.ClockShowBackground, WidgetKind.Day => w.DayShowBackground,
        WidgetKind.SystemMonitor => w.SysMonShowBackground, WidgetKind.Media => w.MediaShowBackground,
        WidgetKind.Calendar => w.CalendarShowBackground, WidgetKind.Weather => w.WeatherShowBackground,
        WidgetKind.Notes => w.NotesShowBackground, WidgetKind.Quote => w.QuoteShowBackground,
        _ => !w.Design(kind).HidePanel
    };

    // Choose the default ink from the actual card rather than the shell theme.
    internal static bool LightCard(WidgetSettings w, WidgetKind kind)
    {
        var d = w.Design(kind);
        if (!ShowPanel(w, kind) || d.PanelOpacity <= 0 || !ParseColor(d.PanelColor, out var start))
            return w.WidgetTheme == 1;
        static double Luma(Color c) => .2126 * c.ScR + .7152 * c.ScG + .0722 * c.ScB;
        var end = ParseColor(d.PanelEnd, out var other) ? other : start;
        return (Luma(start) + Luma(end)) / 2 > .19;
    }

    internal static void ApplyCard(Border border, WidgetSettings w, WidgetKind kind, Thickness? padding = null)
    {
        var d = w.Design(kind);
        bool visible = ShowPanel(w, kind);
        if (padding.HasValue) border.Padding = visible ? padding.Value : new Thickness(4, 2, 4, 2);
        // Keep the border and its contents as vectors when widgets are scaled.
        border.Effect = null;
        border.CornerRadius = new CornerRadius(Math.Clamp(d.Radius, 0, 60));
        border.BorderThickness = new Thickness(visible && d.PanelBorder ? 1 : 0);
        if (!visible)
        {
            border.Background = border.BorderBrush = Brushes.Transparent;
            return;
        }

        bool light = LightCard(w, kind);
        var opacity = Math.Clamp(d.PanelOpacity, 0, 1);
        System.Windows.Media.Brush fill;
        if (ParseColor(d.PanelColor, out var start))
            fill = ParseColor(d.PanelEnd, out var end)
                ? new LinearGradientBrush(start, end, 45) : new SolidColorBrush(start);
        else
            fill = light
                ? new LinearGradientBrush(Color.FromArgb(235, 255, 253, 247), Color.FromArgb(230, 245, 243, 238), 90)
                : new LinearGradientBrush(Color.FromArgb(204, 18, 20, 30), Color.FromArgb(187, 26, 28, 40), 90);
        fill.Opacity = opacity;
        fill.Freeze();
        border.Background = fill;
        border.BorderBrush = new SolidColorBrush(light ? Color.FromArgb(40, 0, 0, 0)
            : Color.FromArgb(48, 255, 255, 255)) { Opacity = opacity };
    }

    /// <summary>
    /// Applies the appropriate text foreground color for a widget based on the current theme.
    /// Dark theme → semi-transparent white; Light theme → dark charcoal.
    /// </summary>
    public static System.Windows.Media.Brush GetWidgetForeground(bool isLightTheme, double opacity = 1.0)
    {
        if (isLightTheme)
        {
            // Dark warm charcoal — readable on the cream background
            return new SolidColorBrush(Color.FromArgb(
                (byte)(0xE8 * opacity), 0x22, 0x1E, 0x18));
        }
        return new SolidColorBrush(Color.FromArgb(
            (byte)(0xF0 * opacity), 0xFF, 0xFF, 0xFF));
    }

    /// <summary>Returns a muted/secondary foreground color (labels, subtitles).</summary>
    public static System.Windows.Media.Brush GetWidgetSubtleForeground(bool isLightTheme)
    {
        if (isLightTheme)
            return new SolidColorBrush(Color.FromArgb(0xEA, 0x3C, 0x36, 0x30));
        return new SolidColorBrush(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF));
    }


    // Preserve the hue of a preset while giving it enough contrast on a pale card.
    internal static SolidColorBrush OnLightCard(System.Windows.Media.Brush input)
    {
        if (input is not SolidColorBrush brush) return new SolidColorBrush(Color.FromRgb(31, 35, 41));
        var c = brush.Color;
        double peak = Math.Max(c.R, Math.Max(c.G, c.B));
        double factor = Math.Min(1, 92 / Math.Max(1, peak));
        return new SolidColorBrush(Color.FromRgb((byte)(c.R * factor), (byte)(c.G * factor), (byte)(c.B * factor)));
    }
}
