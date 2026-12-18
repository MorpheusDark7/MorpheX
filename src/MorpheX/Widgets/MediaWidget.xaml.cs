using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using MorpheX.Core.Configuration;
using MorpheX.Services;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;

namespace MorpheX.Widgets;

public partial class MediaWidget : Window
{
    private const int BarCount = 28;
    private const double MinBarHeight = 2.0;

    private readonly WidgetSettings _settings;
    private readonly AudioPeakMeter _peakMeter = new();
    private readonly SystemMediaManager _mediaManager = new();

    private readonly DispatcherTimer _mediaTimer;
    private readonly System.Diagnostics.Stopwatch _animStopwatch = new();
    private TimeSpan _lastRenderTime;
    private float _smoothedPeak;
    private bool _isRenderingHooked;
    private readonly DispatcherTimer _idleTimer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private readonly PointCollection _wavePoints = new(BarCount - 1);
    private readonly PathFigure _waveFigure = new();

    private readonly Border[] _bars = new Border[BarCount];
    private readonly double[] _currentHeights = new double[BarCount];
    private readonly double[] _frequencyWeights = new double[BarCount];

    private readonly SolidColorBrush _activeBrush = new(System.Windows.Media.Color.FromArgb(255, 255, 255, 255));
    private readonly SolidColorBrush _idleBrush = new(System.Windows.Media.Color.FromArgb(255, 80, 80, 85));

    private double _time;

    public MediaWidget(WidgetSettings settings)
    {
        InitializeComponent();
        _settings = settings;

        Left = settings.MediaX;
        Top = settings.MediaY;
        Width = Math.Max(240, settings.MediaWidth);
        Height = Math.Max(110, settings.MediaHeight);

        UpdateLockState();

        // Precompute frequency weights across bars (slight curve emphasizing bass/mids)
        for (int i = 0; i < BarCount; i++)
        {
            double norm = (double)i / (BarCount - 1);
            _frequencyWeights[i] = 0.7 + 0.6 * Math.Sin(norm * Math.PI) + (1.0 - norm) * 0.2;
            _currentHeights[i] = MinBarHeight;
        }

        // Keep one geometry for the lifetime of the widget. WPF observes point changes.
        for (int i = 1; i < BarCount; i++)
            _wavePoints.Add(new System.Windows.Point());
        _waveFigure.Segments.Add(new PolyLineSegment { Points = _wavePoints });
        WavePath.Data = new PathGeometry { Figures = { _waveFigure } };

        _idleTimer.Tick += (_, _) =>
        {
            if (_peakMeter.GetPeak() > 0)
                StartAnimation();
        };
        VisualizerContainer.SizeChanged += (_, _) =>
        {
            if (_settings.VisualizerStyle == 2) UpdateWaveGeometry();
        };
        _mediaTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _mediaTimer.Tick += async (_, _) => await RefreshMediaInfoAsync();

        Loaded += OnLoaded;
        Closing += OnClosing;
        SizeChanged += OnSizeChanged;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Build equalizer bar elements
        BarsGrid.Children.Clear();
        var brush = GetVisualizerBrush();
        for (int i = 0; i < BarCount; i++)
        {
            var bar = new Border
            {
                Margin = new Thickness(1.5, 0, 1.5, 0),
                CornerRadius = new CornerRadius(3, 3, 1, 1),
                Background = brush,
                VerticalAlignment = VerticalAlignment.Bottom,
                Height = MinBarHeight,
                SnapsToDevicePixels = true
            };
            _bars[i] = bar;
            BarsGrid.Children.Add(bar);
        }

        RefreshVisualizerStyle();

        StartAnimation();
        if (!_settings.MediaShowTrackDetails) return;
        _mediaTimer.Start();

        await _mediaManager.InitializeAsync();
        await RefreshMediaInfoAsync();
    }

    public void RefreshVisualizerStyle()
    {
        ApplyAppearance();

        var brush = GetVisualizerBrush();
        var glow  = GetBarGlow();

        if (_settings.VisualizerStyle == 2) // Waveform
        {
            BarsGrid.Visibility = Visibility.Collapsed;
            BarsGrid.Effect = null;
            WavePath.Visibility = Visibility.Visible;
            WavePath.Stroke = brush;
            WavePath.Effect = glow;
            UpdateWaveGeometry();
        }
        else
        {
            BarsGrid.Visibility = Visibility.Visible;
            BarsGrid.Effect = glow;
            WavePath.Visibility = Visibility.Collapsed;
            WavePath.Effect = null;

            var valignment = _settings.VisualizerStyle == 1
                ? VerticalAlignment.Center
                : VerticalAlignment.Bottom;

            BarsGrid.VerticalAlignment = valignment;
            for (int i = 0; i < BarCount; i++)
            {
                if (_bars[i] != null)
                {
                    _bars[i].Height = _currentHeights[i];
                    _bars[i].VerticalAlignment = valignment;
                    _bars[i].Background = brush;
                    _bars[i].Effect = null;
                }
            }
        }
    }

    public void ApplyTheme() => RefreshVisualizerStyle();

    private void ApplyAppearance()
    {
        Background = System.Windows.Media.Brushes.Transparent;
        bool isLight = _settings.WidgetTheme == 1;
        WidgetStyles.ApplyFrostedGlass(MainCardBorder, _settings.MediaShowBackground, 14, isLightTheme: isLight);
        MainCardBorder.Margin = _settings.MediaShowBackground ? new Thickness(8) : new Thickness(2);

        // Header and track info styling based on theme
        HeaderTitleText.Foreground = WidgetStyles.GetWidgetSubtleForeground(isLight);
        TrackTitleText.Foreground = WidgetStyles.GetWidgetForeground(isLight);
        TrackArtistText.Foreground = WidgetStyles.GetWidgetSubtleForeground(isLight);

        // Media controls buttons background and foreground
        var btnBg = isLight
            ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x18, 0x22, 0x1E, 0x18))
            : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF));
        var playBtnBg = isLight
            ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x28, 0x22, 0x1E, 0x18))
            : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x2A, 0xFF, 0xFF, 0xFF));
        var btnBorder = isLight
            ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x20, 0x22, 0x1E, 0x18))
            : new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x25, 0xFF, 0xFF, 0xFF));
        var btnFg = WidgetStyles.GetWidgetForeground(isLight);

        PrevBtn.Background = btnBg;
        PrevBtn.BorderBrush = btnBorder;
        PrevBtn.Foreground = btnFg;

        PlayPauseBtn.Background = playBtnBg;
        PlayPauseBtn.BorderBrush = btnBorder;
        PlayPauseBtn.Foreground = btnFg;

        NextBtn.Background = btnBg;
        NextBtn.BorderBrush = btnBorder;
        NextBtn.Foreground = btnFg;

        if (_settings.MediaShowTrackDetails)
        {
            if (IsLoaded && !_mediaTimer.IsEnabled) _mediaTimer.Start();
            HeaderRow.Visibility = Visibility.Visible;
            TrackInfoRow.Visibility = Visibility.Visible;
            ControlsRow.Visibility = Visibility.Visible;
            MinHeight = 110;
        }
        else
        {
            _mediaTimer.Stop();
            HeaderRow.Visibility = Visibility.Collapsed;
            TrackInfoRow.Visibility = Visibility.Collapsed;
            ControlsRow.Visibility = Visibility.Collapsed;
            MinHeight = 35;
        }

        ToggleCardMenu.Header = _settings.MediaShowBackground ? "Hide Background Card" : "Show Background Card";
        ToggleDetailsMenu.Header = _settings.MediaShowTrackDetails ? "Hide Track Details" : "Show Track Details";
        ToggleGlowMenu.Header = _settings.VisualizerGlow ? "Hide Glow Effect" : "Show Glow Effect";
        Opacity = Math.Clamp(_settings.VisualizerOpacity > 0 ? _settings.VisualizerOpacity : 1.0, 0.2, 1.0);
    }

    private System.Windows.Media.Brush GetVisualizerBrush()
    {
        return _settings.VisualizerColorMode switch
        {
            1 => (System.Windows.Media.Brush)Resources["BarBrushCyan"],
            2 => (System.Windows.Media.Brush)Resources["BarBrushViolet"],
            3 => (System.Windows.Media.Brush)Resources["BarBrushMint"],
            4 => (System.Windows.Media.Brush)Resources["BarBrushAmber"],
            5 => (System.Windows.Media.Brush)Resources["BarBrushLavender"],
            6 => (System.Windows.Media.Brush)Resources["BarBrushRose"],
            _ => _settings.WidgetTheme == 1
                ? (System.Windows.Media.Brush)Resources["BarBrushDark"]
                : (System.Windows.Media.Brush)Resources["BarBrushWhite"]
        };
    }

    private DropShadowEffect? GetBarGlow()
    {
        if (!_settings.VisualizerGlow) return null;

        var (col, op) = _settings.VisualizerColorMode switch
        {
            1 => (System.Windows.Media.Color.FromRgb(56, 189, 248),  0.75),  // cyan glow
            2 => (System.Windows.Media.Color.FromRgb(168, 85, 247),  0.75),  // violet glow
            3 => (System.Windows.Media.Color.FromRgb(74, 222, 128),  0.75),  // emerald mint glow
            4 => (System.Windows.Media.Color.FromRgb(251, 146, 60),  0.75),  // sunset amber glow
            5 => (System.Windows.Media.Color.FromRgb(167, 139, 250), 0.75),  // lavender glow
            6 => (System.Windows.Media.Color.FromRgb(251, 113, 133), 0.75),  // rose glow
            _ => _settings.WidgetTheme == 1
                ? (System.Windows.Media.Color.FromRgb(34, 30, 24),   0.30)
                : (System.Windows.Media.Color.FromRgb(255, 255, 255), 0.5)   // white glow
        };
        return new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Color = col, Opacity = op };
    }

    private void StartAnimation()
    {
        _idleTimer.Stop();
        if (!_isRenderingHooked)
        {
            _isRenderingHooked = true;
            _animStopwatch.Restart();
            _lastRenderTime = TimeSpan.Zero;
            CompositionTarget.Rendering += OnCompositionRendering;
        }
    }

    private void StopAnimation()
    {
        if (_isRenderingHooked)
        {
            _isRenderingHooked = false;
            CompositionTarget.Rendering -= OnCompositionRendering;
            _animStopwatch.Stop();
        }
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        double dt;
        if (e is RenderingEventArgs renderingArgs)
        {
            if (_lastRenderTime == TimeSpan.Zero)
            {
                dt = 0.016;
            }
            else
            {
                dt = (renderingArgs.RenderingTime - _lastRenderTime).TotalSeconds;
                if (dt < 0.015) return;
            }
            _lastRenderTime = renderingArgs.RenderingTime;
        }
        else
        {
            dt = _animStopwatch.Elapsed.TotalSeconds;
            _animStopwatch.Restart();
        }

        dt = Math.Clamp(dt, 0.001, 0.05);

        float rawPeak = _peakMeter.GetPeak();
        double sens = _settings.VisualizerSensitivity > 0 ? _settings.VisualizerSensitivity : 1.0;
        float targetPeak = (float)Math.Clamp(rawPeak * sens, 0.0, 1.0);

        // Smooth peak tracking (snappy attack, smooth decay)
        if (targetPeak > _smoothedPeak)
        {
            _smoothedPeak += (float)((targetPeak - _smoothedPeak) * Math.Min(1.0, dt * 26.0));
        }
        else
        {
            _smoothedPeak += (float)((targetPeak - _smoothedPeak) * Math.Min(1.0, dt * 7.5));
        }

        _time += dt * 3.2;

        double maxBarHeight = Math.Max(16.0, VisualizerContainer.ActualHeight - 2);

        bool waveform = _settings.VisualizerStyle == 2;
        if (_smoothedPeak > 0.003f)
        {
            LiveIndicator.Fill = _activeBrush;
            double attackRate = 1.0 - Math.Exp(-26.0 * dt);
            double decayRate = 1.0 - Math.Exp(-9.5 * dt);

            for (int i = 0; i < BarCount; i++)
            {
                // Smooth organic harmonic modulation (continuous waves across spectrum, no random stutter)
                double wave1 = Math.Sin(_time * 2.8 + i * 0.45);
                double wave2 = Math.Cos(_time * 1.7 - i * 0.32) * 0.55;
                double wave = 0.82 + 0.28 * (wave1 + wave2);

                double target = MinBarHeight + (maxBarHeight - MinBarHeight) * Math.Clamp(_smoothedPeak * _frequencyWeights[i] * wave, 0.0, 1.0);

                double rate = target > _currentHeights[i] ? attackRate : decayRate;
                _currentHeights[i] += (target - _currentHeights[i]) * rate;
                if (!waveform) _bars[i].Height = _currentHeights[i];
            }
        }
        else
        {
            LiveIndicator.Fill = _idleBrush;

            bool settled = true;
            double decayRate = 1.0 - Math.Exp(-7.0 * dt);
            for (int i = 0; i < BarCount; i++)
            {
                if (_currentHeights[i] > MinBarHeight + 0.05)
                {
                    _currentHeights[i] += (MinBarHeight - _currentHeights[i]) * decayRate;
                    settled = false;
                }
                else
                {
                    _currentHeights[i] = MinBarHeight;
                }
                if (!waveform) _bars[i].Height = _currentHeights[i];
            }

            // Unhook the render loop only after the last bar reaches its resting height.
            if (settled && rawPeak == 0)
            {
                StopAnimation();
                _idleTimer.Start();
            }
        }

        if (_settings.VisualizerStyle == 2)
        {
            UpdateWaveGeometry();
        }
    }

    private void UpdateWaveGeometry()
    {
        double width = Math.Max(50, VisualizerContainer.ActualWidth);
        double height = Math.Max(20, VisualizerContainer.ActualHeight);

        _waveFigure.StartPoint = new System.Windows.Point(0, height - _currentHeights[0]);
        double stepX = width / (BarCount - 1);
        for (int i = 1; i < BarCount; i++)
        {
            double y = Math.Clamp(height - _currentHeights[i], 0, height - 2);
            _wavePoints[i - 1] = new System.Windows.Point(i * stepX, y);
        }
    }

    private bool _refreshing;

    private async Task RefreshMediaInfoAsync()
    {
        if (!_settings.MediaShowTrackDetails || _refreshing) return;
        _refreshing = true;
        var (title, artist, isPlaying) = await _mediaManager.GetCurrentMediaInfoAsync();
        _refreshing = false;
        if (!IsLoaded || !_settings.MediaShowTrackDetails) return;
        Cover.Source = _mediaManager.Artwork;
        Cover.Visibility = Cover.Source == null ? Visibility.Collapsed : Visibility.Visible;
        TrackProgress.Visibility = _mediaManager.Progress.HasValue ? Visibility.Visible : Visibility.Collapsed;
        TrackProgress.Value = _mediaManager.Progress ?? 0;

        if (!string.IsNullOrWhiteSpace(title))
        {
            TrackTitleText.Text = title;
            TrackArtistText.Text = !string.IsNullOrWhiteSpace(artist) ? artist : "Playing";
            PlayPauseBtn.Content = isPlaying ? "⏸" : "▶";
        }
        else
        {
            float peak = _peakMeter.GetPeak();
            if (peak > 0.02f)
            {
                TrackTitleText.Text = "System Audio";
                TrackArtistText.Text = "Playing";
                PlayPauseBtn.Content = "⏸";
            }
            else
            {
                TrackTitleText.Text = "No Media Playing";
                TrackArtistText.Text = "Windows Audio";
                PlayPauseBtn.Content = "▶";
            }
        }
    }

    private async void PlayPauseBtn_Click(object sender, RoutedEventArgs e)
    {
        await _mediaManager.TogglePlayPauseAsync();
        await RefreshMediaInfoAsync();
    }

    private async void PrevBtn_Click(object sender, RoutedEventArgs e)
    {
        await _mediaManager.PreviousTrackAsync();
        await Task.Delay(300);
        await RefreshMediaInfoAsync();
    }

    private async void NextBtn_Click(object sender, RoutedEventArgs e)
    {
        await _mediaManager.NextTrackAsync();
        await Task.Delay(300);
        await RefreshMediaInfoAsync();
    }

    private void Widget_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_settings.WidgetsLocked || _settings.Design(WidgetKind.Media).Locked) return;
        DragMove();
        ScheduleDebouncedSave();
    }

    private void StyleBars_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerStyle = 0;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void StyleMirrored_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerStyle = 1;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void StyleWaveform_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerStyle = 2;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void ToggleCard_Click(object sender, RoutedEventArgs e)
    {
        _settings.MediaShowBackground = !_settings.MediaShowBackground;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void ToggleDetails_Click(object sender, RoutedEventArgs e)
    {
        _settings.MediaShowTrackDetails = !_settings.MediaShowTrackDetails;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void ToggleGlow_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerGlow = !_settings.VisualizerGlow;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void ColorWhite_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerColorMode = 0;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void ColorCyan_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerColorMode = 1;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void ColorViolet_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerColorMode = 2;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void ColorMint_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerColorMode = 3;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void ColorAmber_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerColorMode = 4;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void ColorLavender_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerColorMode = 5;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void ColorRose_Click(object sender, RoutedEventArgs e)
    {
        _settings.VisualizerColorMode = 6;
        RefreshVisualizerStyle();
        ScheduleDebouncedSave();
    }

    private void LockPosition_Click(object sender, RoutedEventArgs e)
    {
        _settings.Design(WidgetKind.Media).Locked = !_settings.Design(WidgetKind.Media).Locked;
        UpdateLockState();
        var app = (App)Application.Current;
        _ = app.SettingsService.SaveAsync();
        app.WidgetService.RefreshLockState();
    }

    public void Reposition()
    {
        Left = _settings.MediaX;
        Top = _settings.MediaY;
        if (_settings.MediaWidth > 50) Width = _settings.MediaWidth;
        if (_settings.MediaHeight > 50) Height = _settings.MediaHeight;
        RefreshVisualizerStyle();
        UpdateLockState();
    }

    public void UpdateLockState()
    {
        WidgetStyles.ApplyLockState(this, MainCardBorder, _settings.WidgetsLocked || _settings.Design(WidgetKind.Media).Locked, hasResizeGrip: true);
        UpdateLockMenuHeader();
    }

    private void ResetSize_Click(object sender, RoutedEventArgs e)
    {
        Width = 300;
        Height = 130;
        _settings.MediaWidth = Width;
        _settings.MediaHeight = Height;
        var app = (App)Application.Current;
        _ = app.SettingsService.SaveAsync();
    }

    private void UpdateLockMenuHeader()
    {
        LockMenuItem.Header = _settings.Design(WidgetKind.Media).Locked ? "Unlock Position" : "Lock Position";
    }

    private void Sensitivity_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && double.TryParse(item.Tag?.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double s))
        {
            _settings.VisualizerSensitivity = s;
            var app = (App)Application.Current;
            _ = app.SettingsService.SaveAsync();
        }
    }

    private void Opacity_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem item && double.TryParse(item.Tag?.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double op))
        {
            _settings.VisualizerOpacity = op;
            ApplyAppearance();
            var app = (App)Application.Current;
            _ = app.SettingsService.SaveAsync();
        }
    }

    private void ReloadWidget_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        app?.WidgetService.ReloadWidget(this);
    }

    private void CloseWidget_Click(object sender, RoutedEventArgs e)
    {
        _settings.MediaEnabled = false;
        var app = (App)Application.Current;
        _ = app.SettingsService.SaveAsync();
        Close();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _settings.MediaWidth = ActualWidth;
        _settings.MediaHeight = ActualHeight;
        ScheduleDebouncedSave();
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        _settings.MediaX = Left;
        _settings.MediaY = Top;
        ScheduleDebouncedSave();
    }

    private void ScheduleDebouncedSave() => WidgetWindowHelper.ScheduleWidgetPositionSave(this);

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        StopAnimation();
        _idleTimer.Stop();
        _mediaTimer.Stop();
        _peakMeter.Dispose();

        _settings.MediaX = Left;
        _settings.MediaY = Top;
        _settings.MediaWidth = ActualWidth;
        _settings.MediaHeight = ActualHeight;

        var app = (App)Application.Current;
        _ = app.SettingsService.SaveAsync();
    }
}
