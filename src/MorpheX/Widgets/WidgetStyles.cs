using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;

namespace MorpheX.Widgets;

public static class WidgetStyles
{
    /// <summary>
    /// Applies the widget card background and border,
    /// automatically switching between dark and light themes.
    /// </summary>
    public static void ApplyFrostedGlass(Border border, bool showBackground, double cornerRadius = 14,
        Thickness? padding = null, bool isLightTheme = false)
    {
        if (showBackground)
        {
            LinearGradientBrush bgBrush;
            LinearGradientBrush borderBrush;
            DropShadowEffect shadow;

            if (isLightTheme)
            {
                // ── Light theme — frosted cream/white glass ──────────────────
                bgBrush = new LinearGradientBrush
                {
                    StartPoint = new System.Windows.Point(0, 0),
                    EndPoint   = new System.Windows.Point(0, 1)
                };
                // High-alpha white so it reads on bright wallpapers too
                bgBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0xEB, 0xFF, 0xFD, 0xF7), 0.0)); // warm cream top
                bgBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0xE6, 0xF5, 0xF3, 0xEE), 1.0)); // soft ivory bottom

                borderBrush = new LinearGradientBrush
                {
                    StartPoint = new System.Windows.Point(0, 0),
                    EndPoint   = new System.Windows.Point(0, 1)
                };
                borderBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF), 0.0)); // bright specular top
                borderBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0x20, 0xA0, 0x90, 0x70), 1.0)); // warm tinted bottom

                shadow = new DropShadowEffect
                {
                    Color       = Color.FromRgb(0xA0, 0x90, 0x70),
                    BlurRadius  = 18,
                    ShadowDepth = 2,
                    Opacity     = 0.18
                };
            }
            else
            {
                // ── Dark theme — rich smoked dark glass ────────────────
                bgBrush = new LinearGradientBrush
                {
                    StartPoint = new System.Windows.Point(0, 0),
                    EndPoint   = new System.Windows.Point(0, 1)
                };
                bgBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0xCC, 0x12, 0x14, 0x1E), 0.0));
                bgBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0xBB, 0x1A, 0x1C, 0x28), 1.0));

                borderBrush = new LinearGradientBrush
                {
                    StartPoint = new System.Windows.Point(0, 0),
                    EndPoint   = new System.Windows.Point(0, 1)
                };
                borderBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF), 0.0));
                borderBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF), 1.0));

                shadow = new DropShadowEffect
                {
                    Color       = Color.FromRgb(0, 0, 0),
                    BlurRadius  = 24,
                    ShadowDepth = 2,
                    Opacity     = 0.50
                };
            }

            border.Background        = bgBrush;
            border.BorderBrush       = borderBrush;
            border.BorderThickness   = new Thickness(1);
            border.CornerRadius      = new CornerRadius(cornerRadius);
            border.Effect            = shadow;

            if (padding.HasValue)
                border.Padding = padding.Value;
        }
        else
        {
            border.Background      = Brushes.Transparent;
            border.BorderBrush     = Brushes.Transparent;
            border.BorderThickness = new Thickness(0);
            border.Effect          = null;

            if (padding.HasValue)
                border.Padding = new Thickness(4, 2, 4, 2);
        }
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
