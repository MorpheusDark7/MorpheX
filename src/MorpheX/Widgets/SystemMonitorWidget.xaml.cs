using MorpheX.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using MorpheX.Core.Configuration;
using MorpheX.Core.Services;
using Application = System.Windows.Application;
using Panel = System.Windows.Controls.Panel;
using StackPanel = System.Windows.Controls.StackPanel;
using Orientation = System.Windows.Controls.Orientation;
using Brushes = System.Windows.Media.Brushes;

namespace MorpheX.Widgets;

public partial class SystemMonitorWidget : Window
{
    private readonly WidgetSettings _settings;
    private ISystemMetricsService? _metricsService;

    public SystemMonitorWidget(WidgetSettings settings, bool preview = false)
    {
        InitializeComponent();
        _settings = settings;
        if (preview) return;

        Left = settings.SystemMonitorX;
        Top  = settings.SystemMonitorY;

        ApplyStylingAndLayout();

        Loaded  += OnLoaded;
        Closing += OnClosing;
    }

    public void RefreshDisplay() => ApplyStylingAndLayout();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        _metricsService = app.SystemMetricsService;
        _metricsService.MetricsUpdated += OnMetricsUpdated;
        app.WidgetService?.ConfigureMetrics();
        _metricsService.Start();

        if (_metricsService.CurrentMetrics != null)
            ApplyMetrics(_metricsService.CurrentMetrics);
    }

    private void OnMetricsUpdated(object? sender, SystemMetrics m)
    {
        Dispatcher.InvokeAsync(() => ApplyMetrics(m));
    }

    private readonly Dictionary<Path, Queue<double>> _history = new();
    private int MeterStyle => _settings.Design(WidgetKind.SystemMonitor).StyleIndex;
    private double ThicknessForSize => _settings.SysMonSize switch { 0 => 2.8, 1 => 3.5, 2 => 4.2, 3 => 5.0, _ => 3.5 };

    internal void ApplyMetrics(SystemMetrics m)
    {
        CpuText.Text  = $"{m.CpuPercent:0}%";
        RamText.Text  = $"{m.RamPercent:0}%";
        GpuText.Text  = $"{m.GpuPercent:0}%";
        DiskText.Text = $"{m.DiskPercent:0}%";

        double gridSize = GetGridSize();
        // Ellipse strokes are inset. Match their centerline, including at fractional scales.
        double radius = (gridSize - 6 - ThicknessForSize) / 2.0;
        double center = gridSize / 2.0;

        if (_settings.SysMonShowCpu) UpdateArc(CpuArc, m.CpuPercent, radius, center, center);
        if (_settings.SysMonShowRam) UpdateArc(RamArc, m.RamPercent, radius, center, center);
        if (_settings.SysMonShowGpu) UpdateArc(GpuArc, m.GpuPercent, radius, center, center);
        if (_settings.SysMonShowDisk) UpdateArc(DiskArc, m.DiskPercent, radius, center, center);
    }

    private void UpdateArc(Path path, double percent, double radius, double cx, double cy)
    {
        percent = Math.Clamp(percent, 0, 100);
        if (MeterStyle == 3) return;
        if (MeterStyle is 1 or 2)
        {
            double width = 3 * cx - 8;
            if (MeterStyle == 1)
            {
                if (percent == 0) { path.Data = Geometry.Empty; return; }
                if (path.Data is not LineGeometry line || line.IsFrozen)
                    path.Data = line = new LineGeometry();
                line.StartPoint = new System.Windows.Point(4, cy * 1.65);
                line.EndPoint = new System.Windows.Point(4 + width * percent / 100, cy * 1.65);
                return;
            }

            // A bounded sample history, updated only when the metrics service publishes.
            const int capacity = 28;
            if (!_history.TryGetValue(path, out var history)) _history[path] = history = new Queue<double>(capacity);
            if (history.Count == capacity) history.Dequeue();
            history.Enqueue(percent);
            var trace = new StreamGeometry();
            using (var drawing = trace.Open())
            {
                int index = 0;
                foreach (var sample in history)
                {
                    var p = new System.Windows.Point(4 + width * index / Math.Max(1, history.Count - 1),
                        cy * (1.86 - .75 * sample / 100));
                    if (index++ == 0) drawing.BeginFigure(p, false, false);
                    else drawing.LineTo(p, true, false);
                }
            }
            trace.Freeze();
            path.Data = trace;
            return;
        }
        percent = Math.Min(percent, 99.99);
        if (percent < 0.5) { path.Data = Geometry.Empty; return; }

        double angle    = percent / 100.0 * 360.0;
        double angleRad = (angle - 90.0) * Math.PI / 180.0;

        double startX = cx, startY = cy - radius;
        double endX   = cx + radius * Math.Cos(angleRad);
        double endY   = cy + radius * Math.Sin(angleRad);

        if (path.Data is not PathGeometry { IsFrozen: false, Figures.Count: 1 } geometry ||
            geometry.Figures[0].Segments.Count != 1 || geometry.Figures[0].Segments[0] is not ArcSegment arc)
        {
            arc = new ArcSegment { SweepDirection = SweepDirection.Clockwise, IsStroked = true };
            var figure = new PathFigure { Segments = { arc } };
            geometry = new PathGeometry { Figures = { figure } };
            path.Data = geometry;
        }
        geometry.Figures[0].StartPoint = new System.Windows.Point(startX, startY);
        arc.Point = new System.Windows.Point(endX, endY);
        arc.Size = new System.Windows.Size(radius, radius);
        arc.IsLargeArc = angle > 180;
    }

    private double GetGridSize()
    {
        return _settings.SysMonSize switch
        {
            0 => 44,
            1 => 56,
            2 => 72,
            3 => 90,
            _ => 56
        };
    }

    public void ApplyStylingAndLayout()
    {
        if (IsLoaded && Application.Current is App host) host.WidgetService?.ConfigureMetrics();
        Background = System.Windows.Media.Brushes.Transparent;
        double gridSize = GetGridSize();
        double ringSize = gridSize - 6;
        double fontSize = _settings.SysMonSize switch { 0 => 10, 1 => 12, 2 => 15, 3 => 18, _ => 12 };
        double labelSize = _settings.SysMonSize switch { 0 => 9, 1 => 10, 2 => 12, 3 => 14, _ => 10 };
        double thickness = ThicknessForSize;
        int style = MeterStyle;
        if (style != 2) _history.Clear();

        var (arcBrush, trackBrush, textBrush, labelBrush, glow) = GetColorScheme();
        if (WidgetStyles.LightCard(_settings, WidgetKind.SystemMonitor) && _settings.SysMonShowBackground)
        {
            arcBrush = WidgetStyles.OnLightCard(arcBrush);
            trackBrush = WidgetStyles.GetWidgetForeground(true, .14);
            textBrush = WidgetStyles.GetWidgetForeground(true);
            labelBrush = WidgetStyles.GetWidgetForeground(true);
        }

        var design = _settings.Design(WidgetKind.SystemMonitor);
        if (WidgetStyles.ParseColor(design.Ink, out var accent))
            arcBrush = new SolidColorBrush(accent);
        // 1. Rebuild CirclesHost panel layout
        Panel newHost = _settings.SysMonOrientation switch
        {
            1 => new StackPanel { Orientation = Orientation.Vertical },
            2 => new UniformGrid { Columns = 2 },
            _ => new StackPanel { Orientation = Orientation.Horizontal }
        };

        // Detach panels from current container
        if (CardBorder.Child is Panel oldPanel)
        {
            oldPanel.Children.Clear();
        }

        CardBorder.Child = newHost;

        // 2. Configure individual panels
        var pairs = new[]
        {
            (CpuPanel,  CpuGrid,  CpuTrack,  CpuArc,  CpuText,  CpuLabel,  _settings.SysMonShowCpu),
            (RamPanel,  RamGrid,  RamTrack,  RamArc,  RamText,  RamLabel,  _settings.SysMonShowRam),
            (GpuPanel,  GpuGrid,  GpuTrack,  GpuArc,  GpuText,  GpuLabel,  _settings.SysMonShowGpu),
            (DiskPanel, DiskGrid, DiskTrack, DiskArc, DiskText, DiskLabel, _settings.SysMonShowDisk)
        };

        foreach (var (panel, grid, track, arc, text, label, visible) in pairs)
        {
            panel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (visible)
            {
                newHost.Children.Add(panel);
            }

            grid.Width = style is 1 or 2 ? gridSize * 1.5 : gridSize;
            grid.Height = style == 3 ? gridSize * .6 : gridSize;
            track.Visibility = style is 1 or 2 or 3 ? Visibility.Collapsed : Visibility.Visible;
            arc.Visibility = style == 3 ? Visibility.Collapsed : Visibility.Visible;
            arc.Data = Geometry.Empty;
            arc.StrokeLineJoin = PenLineJoin.Round;
            text.VerticalAlignment = style is 1 or 2 ? VerticalAlignment.Top : VerticalAlignment.Center;
            text.Margin = style is 1 or 2 ? new Thickness(0, gridSize * .06, 0, 0) : new Thickness(0);
            if (grid.Children.OfType<Line>().FirstOrDefault() is { } old) grid.Children.Remove(old);
            if (style == 1)
                grid.Children.Insert(0, new Line
                {
                    X1 = 4, X2 = grid.Width - 4, Y1 = gridSize * .825, Y2 = gridSize * .825,
                    StrokeThickness = thickness, Stroke = trackBrush,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                });

            track.Width  = ringSize;
            track.Height = ringSize;
            track.Stroke = trackBrush;
            track.StrokeThickness = thickness;

            arc.Stroke = arcBrush;
            arc.StrokeThickness = style == 2 ? Math.Max(1.5, thickness * .55) : thickness;
            arc.Effect = _settings.SysMonGlow ? glow : null;

            text.FontSize = style == 3 ? fontSize * 1.56 : style is 1 or 2 ? fontSize * 1.24 : fontSize;
            text.Foreground = style == 3 ? arcBrush : textBrush;

            label.FontSize = labelSize;
            label.Foreground = labelBrush;
            label.Visibility = _settings.SysMonShowLabels ? Visibility.Visible : Visibility.Collapsed;
        }

        Opacity = Math.Clamp(_settings.SysMonOpacity > 0 ? _settings.SysMonOpacity : 1.0, 0.2, 1.0);

        // 3. Background Card Styling (translucent frosted smoked or cream acrylic)
        WidgetStyles.ApplyCard(CardBorder, _settings, WidgetKind.SystemMonitor, new Thickness(10));

        // Update menu checkmarks
        ToggleCardMenu.Header = _settings.SysMonShowBackground ? "Hide background" : "Show background";
        ToggleLabelsMenu.Header = _settings.SysMonShowLabels ? "Hide meter labels" : "Show meter labels";

        // Force arc redraw with current metrics
        if (_metricsService?.CurrentMetrics != null)
            ApplyMetrics(_metricsService.CurrentMetrics);
    }

    public void ApplyTheme() => RefreshDisplay();

    private (System.Windows.Media.Brush arc, System.Windows.Media.Brush track, System.Windows.Media.Brush text, System.Windows.Media.Brush label, DropShadowEffect? glow) GetColorScheme()
    {
        return _settings.SysMonColorMode switch
        {
            1 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x25, 56, 189, 248)),
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(224, 242, 254)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD0, 56, 189, 248)),
                new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Color = System.Windows.Media.Color.FromRgb(56, 189, 248), Opacity = 0.6 }
            ),
            2 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(74, 222, 128)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x25, 74, 222, 128)),
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 252, 231)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD0, 74, 222, 128)),
                new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Color = System.Windows.Media.Color.FromRgb(74, 222, 128), Opacity = 0.6 }
            ),
            3 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(168, 85, 247)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x25, 168, 85, 247)),
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(243, 232, 255)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD0, 168, 85, 247)),
                new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Color = System.Windows.Media.Color.FromRgb(168, 85, 247), Opacity = 0.6 }
            ),
            4 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 146, 60)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x25, 251, 146, 60)),
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 237, 213)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD0, 251, 146, 60)),
                new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Color = System.Windows.Media.Color.FromRgb(251, 146, 60), Opacity = 0.6 }
            ),
            5 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(167, 139, 250)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x25, 167, 139, 250)),
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 243, 255)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD0, 167, 139, 250)),
                new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Color = System.Windows.Media.Color.FromRgb(167, 139, 250), Opacity = 0.6 }
            ),
            6 => (
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 113, 133)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x25, 251, 113, 133)),
                new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 241, 242)),
                new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD0, 251, 113, 133)),
                new DropShadowEffect { BlurRadius = 10, ShadowDepth = 0, Color = System.Windows.Media.Color.FromRgb(251, 113, 133), Opacity = 0.6 }
            ),
            _ => WidgetStyles.LightCard(_settings, WidgetKind.SystemMonitor)
                ? (
                    new SolidColorBrush(System.Windows.Media.Color.FromRgb(34, 30, 24)),
                    new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x30, 34, 30, 24)),
                    new SolidColorBrush(System.Windows.Media.Color.FromRgb(24, 20, 16)),
                    new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xCC, 34, 30, 24)),
                    null
                )
                : (
                    new SolidColorBrush(System.Windows.Media.Color.FromArgb(235, 255, 255, 255)),
                    new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x22, 255, 255, 255)),
                    new SolidColorBrush(System.Windows.Media.Color.FromArgb(255, 255, 255, 255)),
                    new SolidColorBrush(System.Windows.Media.Color.FromArgb(0xD0, 255, 255, 255)),
                    new DropShadowEffect { BlurRadius = 8, ShadowDepth = 0, Color = System.Windows.Media.Color.FromRgb(255, 255, 255), Opacity = 0.35 }
                )
        };
    }

    private void ToggleCard_Click(object sender, RoutedEventArgs e)
    {
        _settings.SysMonShowBackground = !_settings.SysMonShowBackground;
        ApplyStylingAndLayout();
        Save();
    }

    public void Reposition()
    {
        Left = _settings.SystemMonitorX;
        Top = _settings.SystemMonitorY;
        ApplyStylingAndLayout();
    }

    private void ToggleLabels_Click(object sender, RoutedEventArgs e)
    {
        _settings.SysMonShowLabels = !_settings.SysMonShowLabels;
        ApplyStylingAndLayout();
        Save();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_metricsService != null)
            _metricsService.MetricsUpdated -= OnMetricsUpdated;

        _settings.SystemMonitorX = Left;
        _settings.SystemMonitorY = Top;
        Save();
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        _settings.SystemMonitorX = Left;
        _settings.SystemMonitorY = Top;
        WidgetWindowHelper.ScheduleWidgetPositionSave(this);
    }

    private void Save()
    {
        var app = (App)Application.Current;
        _ = app.SettingsService.SaveAsync();
    }
}
