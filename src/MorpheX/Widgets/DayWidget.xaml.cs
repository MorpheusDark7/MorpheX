using MorpheX.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MorpheX.Core.Configuration;
using Application = System.Windows.Application;

namespace MorpheX.Widgets;

public partial class DayWidget : Window
{
    private readonly WidgetSettings _settings;
    private readonly DispatcherTimer _timer = new();

    public DayWidget(WidgetSettings settings, bool preview = false)
    {
        InitializeComponent();
        _settings = settings;
        if (preview) return;

        Left = settings.DayX;
        Top  = settings.DayY;

        UpdateDayDisplay();

        _timer.Interval = TimeSpan.FromMinutes(1);
        var lastDay = DateTime.Today;
        _timer.Tick += (_, _) =>
        {
            if (lastDay == DateTime.Today) return;
            lastDay = DateTime.Today;
            UpdateDayDisplay();
        };
        _timer.Start();

        Closing += OnClosing;
    }

    public void RefreshDisplay() => UpdateDayDisplay();

    internal static void DrawLetters(System.Windows.Controls.StackPanel letters, WidgetSettings settings)
    {
        letters.Children.Clear();

        string day = ResolveDisplayText(settings);

        double fontSize = settings.DayFontSize switch
        {
            0 => 42,
            1 => 64,
            2 => 86,
            3 => 110,
            4 => 140,
            5 => 180,
            _ => 64
        };

        var design = settings.Design(WidgetKind.Day);
        var preset = GetColorBrush(settings);
        if (WidgetStyles.LightCard(settings, WidgetKind.Day))
        {
            if (settings.DayColorMode == 0) preset = WidgetStyles.GetWidgetForeground(true);
            else if (settings.DayShowBackground) preset = WidgetStyles.OnLightCard(preset);
        }
        var brush = WidgetFonts.Ink(design, preset);
        letters.Orientation = design.Vertical ? System.Windows.Controls.Orientation.Vertical : System.Windows.Controls.Orientation.Horizontal;
        var fontFamily = WidgetFonts.Resolve(WidgetFonts.Day, settings.DayFontMode);

        fontFamily = WidgetFonts.Face(design.Font, fontFamily);
        day = WidgetFonts.DisplayText(design.Font, day);
        bool isAnurati = (settings.DayFontMode == 0 && design.Font == "") ||
            fontFamily.Source.EndsWith("#Anurati", StringComparison.OrdinalIgnoreCase) ||
            fontFamily.Source.Equals("Anurati", StringComparison.OrdinalIgnoreCase);
        if (isAnurati)
        {
            day = day.ToUpperInvariant();
        }

        double baseSpacing = fontSize * LetterSpacing(settings);

        var glyphs = System.Globalization.StringInfo.GetTextElementEnumerator(day);
        while (glyphs.MoveNext())
        {
            string c = glyphs.GetTextElement();
            double rightMargin = (glyphs.ElementIndex + c.Length == day.Length) ? 0 : baseSpacing;
            double leftMargin = 0;

            // Extra space keeps Anurati's narrow I legible in FRIDAY.
            if (isAnurati && (c == "I" || c == "i"))
            {
                leftMargin = baseSpacing * 0.85;
                rightMargin += baseSpacing * 1.05;
            }

            var tb = new TextBlock
            {
                Text = c,
                FontSize = fontSize,
                FontFamily = fontFamily,
                FontWeight = FontWeight.FromOpenTypeWeight(design.Weight is >= 100 and <= 950 ? design.Weight : 400),
                Foreground = brush,
                Margin = design.Vertical ? new Thickness(0,0,0, design.LineGap) : new Thickness(leftMargin, 0, rightMargin, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextOptions.SetTextRenderingMode(tb, TextRenderingMode.Auto);
            TextOptions.SetTextFormattingMode(tb, TextFormattingMode.Display);
            if (design.StyleIndex == 1 && letters.Children.Count % 2 == 1) tb.Opacity = .55;
            if (design.StyleIndex == 2) tb.TextDecorations = TextDecorations.Underline;
            if (design.StyleIndex == 3)
                letters.Children.Add(new Border { Child = tb, BorderBrush = brush, BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(2) });
            else letters.Children.Add(tb);
        }
    }

    internal static double LetterSpacing(WidgetSettings settings)
    {
        var design = settings.Design(WidgetKind.Day);
        return design.Tracking ?? settings.DaySpacingMode switch
        {
            0 => .10,
            2 => .36,
            _ => settings.DayFontMode == 0 && design.Font == "" ? .24 : .14
        };
    }

    private static string ResolveDisplayText(WidgetSettings _settings)
    {
        if (_settings.DayUseCustomText && !string.IsNullOrWhiteSpace(_settings.DayCustomText))
            return _settings.DayCustomText;

        string day = DateTime.Now.ToString("dddd");
        return _settings.DayCaseMode switch
        {
            1 => System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(day.ToLowerInvariant()),
            2 => day.ToLowerInvariant(),
            _ => day.ToUpperInvariant()
        };
    }

    private void UpdateDayDisplay()
    {
        Background = WidgetWindowHelper.MicroAlphaBrush;
        DrawLetters(DayLettersPanel, _settings);

        WidgetStyles.ApplyCard(CardBorder, _settings, WidgetKind.Day, new Thickness(14, 6, 14, 6));
        ToggleCardMenu.Header = _settings.DayShowBackground ? "Hide background" : "Show background";

        if (_settings.DayGlow)
        {
            var glowColor = _settings.DayColorMode switch
            {
                2 => System.Windows.Media.Color.FromRgb(56, 189, 248),
                3 => System.Windows.Media.Color.FromRgb(74, 222, 128),
                4 => System.Windows.Media.Color.FromRgb(192, 132, 252),
                5 => System.Windows.Media.Color.FromRgb(251, 146, 60),
                6 => System.Windows.Media.Color.FromRgb(251, 191, 36),
                7 => System.Windows.Media.Color.FromRgb(251, 113, 133),
                8 => System.Windows.Media.Color.FromRgb(244, 63, 94),
                _ => System.Windows.Media.Color.FromRgb(255, 255, 255)
            };
            DayLettersPanel.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 0, Color = glowColor, Opacity = 0.75 };
        }
        else
        {
            DayLettersPanel.Effect = null;
        }

        Opacity = Math.Clamp(_settings.DayOpacity > 0 ? _settings.DayOpacity : 1.0, 0.2, 1.0);
    }

    public void ApplyTheme() => UpdateDayDisplay();

    private static System.Windows.Media.Brush GetColorBrush(WidgetSettings _settings)
    {
        return _settings.DayColorMode switch
        {
            0 => new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 255, 255, 255)), // Pure White
            1 => new SolidColorBrush(System.Windows.Media.Color.FromArgb(140, 203, 213, 225)), // Dim Slate
            2 => new SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248)),        // Electric Cyan
            3 => new SolidColorBrush(System.Windows.Media.Color.FromRgb(74, 222, 128)),        // Neon Mint
            4 => new SolidColorBrush(System.Windows.Media.Color.FromRgb(192, 132, 252)),       // Cyber Violet
            5 => new SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 146, 60)),        // Sunset Orange
            6 => new SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 191, 36)),        // Amber Gold
            7 => new SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 113, 133)),       // Rose Pink
            8 => new SolidColorBrush(System.Windows.Media.Color.FromRgb(244, 63, 94)),         // Crimson Red
            9 => new SolidColorBrush(System.Windows.Media.Color.FromRgb(167, 139, 250)),       // Soft Lavender (#A78BFA)
            10 => new SolidColorBrush(System.Windows.Media.Color.FromRgb(137, 180, 250)),      // Frost Sky (#89B4FA)
            _ => new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 255, 255, 255))
        };
    }

    private void ToggleCard_Click(object sender, RoutedEventArgs e)
    {
        _settings.DayShowBackground = !_settings.DayShowBackground;
        UpdateDayDisplay();
        Save();
    }

    private void CustomText_Click(object sender, RoutedEventArgs e)
    {
        // Simple inline input via an InputBox-style dialog
        var dlg = new CustomTextInputDialog(_settings.DayCustomText ?? string.Empty)
        {
            Owner = this
        };
        if (dlg.ShowDialog() == true)
        {
            _settings.DayCustomText   = dlg.EnteredText;
            _settings.DayUseCustomText = true;
            UpdateDayDisplay();
            Save();
        }
    }

    private void AutoDay_Click(object sender, RoutedEventArgs e)
    {
        _settings.DayUseCustomText = false;
        UpdateDayDisplay();
        Save();
    }

    public void Reposition()
    {
        Left = _settings.DayX;
        Top = _settings.DayY;
        UpdateDayDisplay();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _timer.Stop();
        _settings.DayX = Left;
        _settings.DayY = Top;
        Save();
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        _settings.DayX = Left;
        _settings.DayY = Top;
        WidgetWindowHelper.ScheduleWidgetPositionSave(this);
    }

    private void Save()
    {
        var app = (App)Application.Current;
        _ = app.SettingsService.SaveAsync();
    }
}
