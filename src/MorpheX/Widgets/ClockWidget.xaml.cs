using MorpheX.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using MorpheX.Core.Configuration;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;

namespace MorpheX.Widgets;

public partial class ClockWidget : Window
{
    private readonly DispatcherTimer _timer;
    private ClockFace? _face;
    private readonly WidgetSettings _settings;


    public ClockWidget(WidgetSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        WidgetFonts.PopulateMenu(FontMenu, WidgetFonts.Clock, FontPreset_Click);

        Left = settings.ClockX;
        Top  = settings.ClockY;

        ApplyAppearance();
        UpdateLockState();

        _timer = new DispatcherTimer();
        _timer.Tick += (_, _) => Tick();
        Tick();
        _timer.Start();

        Closing += OnClosing;
    }

    public void RefreshFormat()
    {
        ApplyAppearance();
        Tick();
    }

    private void Tick()
    {
        var now = DateTime.Now;
        // Wake at the next visible change, including when seconds are toggled.
        long period = _settings.ClockShowSeconds ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMinute;
        _timer.Interval = TimeSpan.FromMilliseconds(Math.Ceiling(
            (period - now.Ticks % period) / (double)TimeSpan.TicksPerMillisecond));
        if (_face?.Visibility == Visibility.Visible) { _face.Update(now); return; }
        string format = _settings.ClockIs24Hour
            ? (_settings.ClockShowSeconds ? "HH:mm:ss" : "HH:mm")
            : (_settings.ClockShowSeconds ? "h:mm:ss tt" : "h:mm tt");
        string timeStr = now.ToString(format);
        string dateStr = now.ToString("dddd, MMMM d");

        if (TimeText.Text != timeStr)
            TimeText.Text = timeStr;
        if (DateText.Text != dateStr)
            DateText.Text = dateStr;
    }

    public void ApplyAppearance()
    {
        double size = _settings.ClockFontSize switch
        {
            0 => 40,
            1 => 64,
            2 => 88,
            3 => 112,
            4 => 140,
            _ => 64
        };

        TimeText.FontSize = size;
        DateText.FontSize = size switch { >= 110 => 18, >= 80 => 16, <= 40 => 11, _ => 13 };

        // Color
        var (timeBrush, dateBrush) = GetColorBrushes(_settings);
        TimeText.Foreground = timeBrush;
        DateText.Foreground = dateBrush;

        TimeText.FontFamily = WidgetFonts.Resolve(WidgetFonts.Clock, _settings.ClockFontMode);

        // Date visibility
        DateText.Visibility = _settings.ClockShowDate ? Visibility.Visible : Visibility.Collapsed;

        // Enforce micro-alpha transparent window background so DWM never treats window as hollow or renders white fallback
        Background = WidgetWindowHelper.MicroAlphaBrush;

        // Card background (translucent smoked glass, not an opaque black box)
        WidgetStyles.ApplyFrostedGlass(CardBorder, _settings.ClockShowBackground, 16, new Thickness(14, 8, 14, 8), _settings.WidgetTheme == 1);

        // Alignment
        var align = _settings.ClockTextAlignment switch
        {
            1 => System.Windows.HorizontalAlignment.Center,
            2 => System.Windows.HorizontalAlignment.Right,
            _ => System.Windows.HorizontalAlignment.Left
        };
        TimeText.HorizontalAlignment = align;
        DateText.HorizontalAlignment = align;

        // Glow
        if (_settings.ClockGlow)
        {
            var glowColor = _settings.ClockColorMode switch
            {
                2 => System.Windows.Media.Color.FromRgb(56, 189, 248),
                3 => System.Windows.Media.Color.FromRgb(74, 222, 128),
                4 => System.Windows.Media.Color.FromRgb(168, 85, 247),
                5 => System.Windows.Media.Color.FromRgb(251, 146, 60),
                6 => System.Windows.Media.Color.FromRgb(251, 191, 36),
                7 => System.Windows.Media.Color.FromRgb(196, 181, 253),
                8 => System.Windows.Media.Color.FromRgb(251, 113, 133),
                9 => System.Windows.Media.Color.FromRgb(147, 197, 253),
                10 => System.Windows.Media.Color.FromRgb(244, 63, 94),
                _ => System.Windows.Media.Color.FromRgb(255, 255, 255)
            };
            TimeText.Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Color = glowColor, Opacity = 0.75, RenderingBias = RenderingBias.Performance };
        }
        else
        {
            TimeText.Effect = null;
        }

        var style = _settings.Design(WidgetKind.Clock);
        // Keep existing profiles on the original lightweight text path.
        bool custom = style.AutoContrast || style.Layout != ClockLayout.Classic || style.Font != "" || style.TimeZone != ""
            || style.Weight != 0 || style.Separator != ":" || style.DateFormat != "" || !style.PadHours
            || style.DateFont != "" || style.MinuteFont != "" || style.Tracking.HasValue || style.Vertical
            || style.Ink != "" || style.Gradient != "" || style.Outline > 0 || style.LineGap != 0
            || style.MinuteOpacity != 1 || style.DateOpacity != 1 || style.Shadow != 0;
        Classic.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
        if (custom)
        {
            if (_face == null) FaceHost.Children.Add(_face = new ClockFace());
            _face.Visibility = Visibility.Visible;
            _face.Configure(_settings, size, timeBrush, dateBrush, DateTime.Now);
            _face.Effect = style.Shadow > 0 ? new DropShadowEffect { BlurRadius = style.Shadow, ShadowDepth = 2 } : TimeText.Effect;
        }
        else if (_face != null) _face.Visibility = Visibility.Collapsed;
        CardBorder.CornerRadius = new CornerRadius(Math.Clamp(style.Radius, 0, 60));
        if (CardBorder.Background is { IsFrozen: false } bg) bg.Opacity = Math.Clamp(style.PanelOpacity, 0, 1);

        // Opacity
        Opacity = Math.Clamp(_settings.ClockOpacity > 0 ? _settings.ClockOpacity : 1.0, 0.2, 1.0);

        // Context menu headers
        ToggleFormatMenu.Header  = _settings.ClockIs24Hour ? "Format: 24-Hour (click for 12h)" : "Format: 12-Hour (click for 24h)";
        ToggleSecondsMenu.Header = _settings.ClockShowSeconds ? "Hide Seconds" : "Show Seconds";
        ToggleDateMenu.Header    = _settings.ClockShowDate ? "Hide Date Line" : "Show Date Line";
        ToggleCardMenu.Header    = _settings.ClockShowBackground ? "Hide Background Card" : "Show Background Card";
        ToggleGlowMenu.Header    = _settings.ClockGlow ? "Hide Neon Glow" : "Show Neon Glow";
    }

    public void ApplyTheme()
    {
        ApplyAppearance();
        Tick();
    }

    internal static (System.Windows.Media.Brush time, System.Windows.Media.Brush date) GetColorBrushes(WidgetSettings _settings)
    {
        return _settings.ClockColorMode switch
        {
            1 => (
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(200, 203, 213, 225)), // Dim Slate
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(120, 148, 163, 184))
            ),
            2 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248)),        // Electric Cyan
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 56, 189, 248))
            ),
            3 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(74, 222, 128)),        // Neon Mint
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 74, 222, 128))
            ),
            4 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(192, 132, 252)),       // Cyber Violet
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 192, 132, 252))
            ),
            5 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 146, 60)),        // Sunset Orange
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 251, 146, 60))
            ),
            6 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 191, 36)),        // Amber Gold
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 251, 191, 36))
            ),
            7 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(167, 139, 250)),       // Soft Lavender (#A78BFA)
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 167, 139, 250))
            ),
            8 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 113, 133)),       // Rose Pink (#FB7185)
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 251, 113, 133))
            ),
            9 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(137, 180, 250)),       // Frost Sky (#89B4FA)
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 137, 180, 250))
            ),
            10 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(244, 63, 94)),         // Crimson Red (#F43F5E)
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 244, 63, 94))
            ),
            _ => _settings.WidgetTheme == 1
                ? (
                    new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 34, 30, 24)),  // Crisp dark charcoal for light mode
                    new SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 68, 56, 40))
                )
                : (
                    new SolidColorBrush(System.Windows.Media.Color.FromArgb(240, 255, 255, 255)), // Pure White
                    new SolidColorBrush(System.Windows.Media.Color.FromArgb(140, 255, 255, 255))
                )
        };
    }

    private void Widget_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_settings.WidgetsLocked || _settings.Design(WidgetKind.Clock).Locked) return;

        if (e.ClickCount == 2)
        {
            _settings.ClockIs24Hour = !_settings.ClockIs24Hour;
            ApplyAppearance();
            Tick();
            Save();
            return;
        }

        DragMove();
        Save();
    }

    private void ToggleFormat_Click(object sender, RoutedEventArgs e)
    {
        _settings.ClockIs24Hour = !_settings.ClockIs24Hour;
        ApplyAppearance();
        Tick();
        Save();
    }

    private void ToggleDate_Click(object sender, RoutedEventArgs e)
    {
        _settings.ClockShowDate = !_settings.ClockShowDate;
        ApplyAppearance();
        Save();
    }

    private void ToggleCard_Click(object sender, RoutedEventArgs e)
    {
        _settings.ClockShowBackground = !_settings.ClockShowBackground;
        ApplyAppearance();
        Save();
    }

    private void SizePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && int.TryParse(item.Tag?.ToString(), out int val))
        {
            _settings.ClockFontSize = val;
            ApplyAppearance();
            Save();
        }
    }

    private void ColorPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && int.TryParse(item.Tag?.ToString(), out int val))
        {
            _settings.ClockColorMode = val;
            ApplyAppearance();
            Save();
        }
    }

    private void FontPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && int.TryParse(item.Tag?.ToString(), out int val))
        {
            _settings.Design(WidgetKind.Clock).Font = "";
            _settings.ClockFontMode = val;
            ApplyAppearance();
            Save();
        }
    }

    private void LockPosition_Click(object sender, RoutedEventArgs e)
    {
        _settings.Design(WidgetKind.Clock).Locked = !_settings.Design(WidgetKind.Clock).Locked;
        UpdateLockState();
        Save();
        (Application.Current as App)?.WidgetService.RefreshLockState();
    }

    public void Reposition()
    {
        // Setting Left can synchronously update both saved coordinates.
        var (x, y) = (_settings.ClockX, _settings.ClockY);
        Left = x;
        Top = y;
        ApplyAppearance();
        Tick();
        UpdateLockState();
    }

    public void UpdateLockState()
    {
        WidgetStyles.ApplyLockState(this, CardBorder, _settings.WidgetsLocked || _settings.Design(WidgetKind.Clock).Locked);
        LockMenuItem.Header = _settings.Design(WidgetKind.Clock).Locked ? "Unlock Position" : "Lock Position";
    }

    private void ToggleSeconds_Click(object sender, RoutedEventArgs e)
    {
        _settings.ClockShowSeconds = !_settings.ClockShowSeconds;
        ApplyAppearance();
        Tick();
        Save();
    }

    private void ToggleGlow_Click(object sender, RoutedEventArgs e)
    {
        _settings.ClockGlow = !_settings.ClockGlow;
        ApplyAppearance();
        Save();
    }

    private void Align_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && int.TryParse(item.Tag?.ToString(), out int a))
        {
            _settings.ClockTextAlignment = a;
            ApplyAppearance();
            Save();
        }
    }

    private void Opacity_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && double.TryParse(item.Tag?.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double op))
        {
            _settings.ClockOpacity = op;
            ApplyAppearance();
            Save();
        }
    }

    private void ReloadWidget_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        app?.WidgetService.ReloadWidget(this);
    }

    private void CloseWidget_Click(object sender, RoutedEventArgs e)
    {
        _settings.ClockEnabled = false;
        Save();
        Close();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _timer.Stop();
        _settings.ClockX = Left;
        _settings.ClockY = Top;
        Save();
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        _settings.ClockX = Left;
        _settings.ClockY = Top;
        WidgetWindowHelper.ScheduleWidgetPositionSave(this);
    }

    private void Save()
    {
        if (Application.Current is App app)
            _ = app.SettingsService.SaveAsync();
    }
}
