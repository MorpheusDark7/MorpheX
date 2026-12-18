using MorpheX.Core.Configuration;
using MorpheX.Widgets;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brushes = System.Windows.Media.Brushes;
using Cursors = System.Windows.Input.Cursors;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Point = System.Windows.Point;
using Screen = System.Windows.Forms.Screen;

namespace MorpheX.Services;

// The edit layer lives inside the existing transparent HWND. No extra desktop
// windows, polling or composition callbacks are needed when editing is off.
internal sealed class WidgetFrame
{
    internal Window Window { get; }
    internal WidgetSettings Options { get; }
    internal WidgetKind Kind { get; }
    internal WidgetDesign Design => Options.Design(Kind);
    internal bool Resizable => Kind is WidgetKind.Media or WidgetKind.Notes;
    private readonly WidgetService _service;
    private readonly Grid _root = new() { Background = WidgetWindowHelper.MicroAlphaBrush };
    private readonly Border _content = new();
    private Grid? _handles;
    private readonly ScaleTransform _scale = new();
    internal bool Locked => Options.WidgetsLocked || Design.Locked;

    internal WidgetFrame(WidgetService service, Window window, WidgetSettings options, WidgetKind kind)
    {
        (_service, Window, Options, Kind) = (service, window, options, kind);
        var content = (UIElement)window.Content;
        window.Content = null;
        _content.Child = content;
        _content.LayoutTransform = _scale;
        _root.Children.Add(_content);
        window.Content = _root;
        BuildMenu();
        _root.MouseLeftButtonDown += BeginDrag;
        _root.MouseMove += Drag;
        _root.MouseLeftButtonUp += (_, _) => _root.ReleaseMouseCapture();
        _root.LostMouseCapture += (_, _) =>
        {
            if (_moving) FinishMove();
            _moving = false;
        };
        if (kind is WidgetKind.Clock or WidgetKind.Day or WidgetKind.Quote && System.Windows.Application.Current is App app)
        {
            app.SettingsService.SettingsChanged += OnSaved;
            window.Closed += (_, _) => app.SettingsService.SettingsChanged -= OnSaved;
        }
    }

    private readonly MenuItem _lock = new();
    private readonly MenuItem _edit = new();
    private Point _origin, _start;
    private bool _moving;

    private void BuildMenu()
    {
        var menu = Window.ContextMenu ??= new ContextMenu();
        menu.Opened += (_, _) => RefreshMenuColors();
        var customize = new MenuItem { Header = "Customize…" };
        customize.Click += (_, _) => (System.Windows.Application.Current as App)?.CustomizeWidget(this);
        if (menu.Items.Count != 0) menu.Items.Insert(0, new Separator());
        menu.Items.Insert(0, customize);
        menu.Items.Insert(1, _edit);
        menu.Items.Insert(2, _lock);
        _edit.Click += (_, _) =>
        {
            if (Locked)
            {
                _service.SetLocked(Kind, Options, false);
                _service.SetEditing(true, this);
                Save();
            }
            else _service.SetEditing(!_service.IsEditing(this), this);
        };
        _lock.Click += (_, _) =>
        {
            _service.SetLocked(Kind, Options, !Locked);
            Save();
        };
        menu.Items.Add(new Separator());
        var hide = new MenuItem { Header = "Hide widget" };
        hide.Click += (_, _) =>
        {
            Options.Enable(Kind, false);
            Window.Close();
            Save();
        };
        menu.Items.Add(hide);
    }

    private void RefreshMenuColors()
    {
        // A closed popup is outside the window tree and may retain the old theme.
        if (Window.ContextMenu is not { } menu || System.Windows.Application.Current is not App app) return;
        menu.Background = (System.Windows.Media.Brush)app.FindResource("MxStatusBarBrush");
        menu.Foreground = (System.Windows.Media.Brush)app.FindResource("TextFillColorPrimaryBrush");
        menu.BorderBrush = (System.Windows.Media.Brush)app.FindResource("DividerStrokeColorDefaultBrush");
        foreach (var item in menu.Items.OfType<MenuItem>()) item.Foreground = menu.Foreground;
    }

    private void Save()
    {
        if (System.Windows.Application.Current is App app) _ = app.SettingsService.SaveAsync();
    }

    // Handle only unconsumed presses. Buttons, text editing and resize thumbs own their input.
    private void BeginDrag(object sender, MouseButtonEventArgs e)
    {
        if (Locked || _service.IsEditing(this) || e.ButtonState != MouseButtonState.Pressed) return;
        if (e.ClickCount == 2 && Window is ClockWidget clock)
        {
            Options.ClockIs24Hour = !Options.ClockIs24Hour;
            clock.RefreshFormat();
            Save();
        }
        else if (e.ClickCount == 2 && Window is QuoteWidget quote)
            quote.NextQuote_Click(sender, e);
        else
        {
            _origin = new Point(Window.Left, Window.Top);
            _start = Window.PointToScreen(e.GetPosition(Window));
            _root.CaptureMouse();
        }
        e.Handled = true;
    }

    private void Drag(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_root.IsMouseCaptured) return;
        if (Locked || _service.IsEditing(this) || e.LeftButton != MouseButtonState.Pressed)
        {
            _root.ReleaseMouseCapture();
            return;
        }
        var delta = Window.PointToScreen(e.GetPosition(Window)) - _start;
        var dpi = VisualTreeHelper.GetDpi(Window);
        var dx = delta.X / dpi.DpiScaleX;
        var dy = delta.Y / dpi.DpiScaleY;
        if (!_moving)
        {
            if (Math.Abs(dx) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(dy) < SystemParameters.MinimumVerticalDragDistance) return;
            _service.BeginMove();
            _moving = true;
        }
        MoveTo(_origin.X + dx, _origin.Y + dy);
    }

    internal void MoveTo(double left, double top)
    {
        if (Locked) return;
        if (!string.IsNullOrWhiteSpace(Design.Group))
            foreach (var other in _service.Frames)
                if (other != this && !other.Locked && other.Design.Group == Design.Group)
                {
                    other.Window.Left += left - Window.Left;
                    other.Window.Top += top - Window.Top;
                }
        Window.Left = left;
        Window.Top = top;
    }

    private void FinishMove()
    {
        Design.Monitor = Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(Window).Handle).DeviceName;
        Options.Move(Kind, Window.Left, Window.Top);
        WidgetWindowHelper.ScheduleWidgetPositionSave(Window);
    }

    private string? _samplePath;
    private BitmapSource? _sample;

    private void OnSaved(object? sender, EventArgs args)
    {
        if (Design.AutoContrast)
            Window.Dispatcher.InvokeAsync(() => { if (Window.IsLoaded && SampleContrast()) Refresh(); });
    }

    // Use the wallpaper thumbnail (or a video's poster), never desktop pixels.
    // The same tiny bitmap serves every position change until the wallpaper changes.
    private bool SampleContrast()
    {
        if (!Window.IsLoaded || !Design.AutoContrast || System.Windows.Application.Current is not App app) return false;
        var screen = Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(Window).Handle);
        string? path = app.WallpaperService?.GetActiveWallpaper(screen.DeviceName)?.ThumbnailPath;
        string previous = Design.SampledInk;
        Design.SampledInk = "";
        try
        {
            if (_samplePath != path)
            {
                _sample = null;
                _samplePath = path;
                if (path != null && !path.StartsWith(@"\\") && System.IO.File.Exists(path))
                {
                    var source = new BitmapImage();
                    source.BeginInit();
                    source.CacheOption = BitmapCacheOption.OnLoad;
                    source.DecodePixelWidth = 48;
                    source.DecodePixelHeight = 27;
                    source.UriSource = new Uri(path);
                    source.EndInit();
                    _sample = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
                }
            }
            if (_sample != null)
            {
                var point = Window.PointToScreen(new Point(Window.ActualWidth / 2, Window.ActualHeight / 2));
                var bounds = screen.Bounds;
                int x = Math.Clamp((int)((point.X - bounds.Left) * 48 / bounds.Width), 1, 46);
                int y = Math.Clamp((int)((point.Y - bounds.Top) * 27 / bounds.Height), 1, 25);
                byte[] pixels = new byte[36];
                _sample.CopyPixels(new Int32Rect(x - 1, y - 1, 3, 3), pixels, 12, 0);
                int total = 0;
                for (int i = 0; i < pixels.Length; i += 4)
                    total += 3 * pixels[i + 2] + 6 * pixels[i + 1] + pixels[i];
                Design.SampledInk = total > 90 * 135 ? "#101216" : "#FFFFFF";
            }
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Wallpaper preview unavailable"); }
        return previous != Design.SampledInk;
    }

    public void Refresh()
    {
        SampleContrast();
        switch (Window)
        {
            case ClockWidget clock: clock.RefreshFormat(); break;
            case DayWidget day: day.RefreshDisplay(); break;
            case QuoteWidget quote: quote.RefreshDisplay(); break;
            case NotesWidget notes: notes.RefreshDisplay(); break;
            case MediaWidget media: media.RefreshVisualizerStyle(); break;
            case WeatherWidget weather: weather.ApplyCustomizations(); break;
            case SystemMonitorWidget metrics: metrics.RefreshDisplay(); break;
            case CalendarWidget calendar: calendar.RefreshDisplay(); break;
            case UtilityWidget utility: utility.Refresh(); break;
        }
        Sync();
    }

    internal void Sync()
    {
        RefreshMenuColors();
        _lock.Header = Locked ? "Unlock position" : "Lock position";
        var editing = _service.IsEditing(this);
        _edit.Header = Locked ? "Unlock to move and resize" : editing ? "Finish editing" : "Move and resize";
        _edit.ToolTip = Locked ? "Unlock only this widget and show its resize handles." : null;
        _root.Cursor = Locked ? Cursors.Arrow : Cursors.SizeAll;
        _scale.ScaleX = _scale.ScaleY = Resizable ? 1 : Math.Clamp(Design.Scale, .35, 3);
        if (Resizable) Window.ResizeMode = Locked || editing ? ResizeMode.NoResize : ResizeMode.CanResizeWithGrip;
        WidgetWindowHelper.SetClickThrough(Window, !editing && Design.PassThrough);
        bool visible = editing && !Locked;
        if (visible && _handles == null) _root.Children.Add(_handles = BuildHandles());
        if (_handles != null) _handles.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void RestorePosition()
    {
        var (x, y) = Options.Position(Kind);
        Window.Left = x;
        Window.Top = y;
        if (!Window.IsLoaded) return;
        Window.UpdateLayout();
        if (SampleContrast()) Refresh();
        var point = Window.PointToScreen(new Point(Window.ActualWidth / 2, Window.ActualHeight / 2));
        if (Screen.AllScreens.Any(s => s.WorkingArea.Contains((int)point.X, (int)point.Y))) return;
        var target = Screen.AllScreens.FirstOrDefault(s => s.DeviceName == Design.Monitor) ?? Screen.PrimaryScreen;
        if (target != null) CenterOn(target);
    }

    internal void CenterOn(Screen screen)
    {
        var b = screen.WorkingArea;
        var dpi = VisualTreeHelper.GetDpi(Window);
        Window.Left = b.X / dpi.DpiScaleX + Math.Max(0, (b.Width / dpi.DpiScaleX - Window.ActualWidth) / 2);
        Window.Top = b.Y / dpi.DpiScaleY + Math.Max(0, (b.Height / dpi.DpiScaleY - Window.ActualHeight) / 2);
        Design.Monitor = screen.DeviceName;
    }

    private Grid BuildHandles()
    {
        var grid = new Grid();
        var border = new Border { BorderBrush = Brushes.DeepSkyBlue, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5) };
        grid.Children.Add(border);
        var dimensions = new TextBlock
        {
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(6, 2, 6, 2),
            Background = Brushes.Black,
            Foreground = Brushes.White,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold
        };
        System.Windows.Controls.Panel.SetZIndex(dimensions, 1);
        grid.Children.Add(dimensions);
        foreach (int h in new[] { 0, -1, 1 })
            foreach (int v in new[] { 0, -1, 1 })
            {
                bool move = h == 0 && v == 0;
                var thumb = new Thumb
                {
                    HorizontalAlignment = move ? HorizontalAlignment.Stretch : h < 0 ? HorizontalAlignment.Left : h > 0 ? HorizontalAlignment.Right : HorizontalAlignment.Center,
                    VerticalAlignment = move ? VerticalAlignment.Stretch : v < 0 ? VerticalAlignment.Top : v > 0 ? VerticalAlignment.Bottom : VerticalAlignment.Center,
                    Cursor = move ? Cursors.SizeAll : h == 0 ? Cursors.SizeNS : v == 0 ? Cursors.SizeWE : h == v ? Cursors.SizeNWSE : Cursors.SizeNESW,
                    Background = move ? Brushes.Transparent : Brushes.DeepSkyBlue,
                    Width = move ? double.NaN : 11,
                    Height = move ? double.NaN : 11,
                    Opacity = move ? .01 : 1,
                    ToolTip = move ? "Move · Alt disables snapping" : "Resize · Double-click to reset"
                };
                grid.Children.Add(thumb);
                Point start = default;
                double x = 0, y = 0, width = 0, height = 0, scale = 1;
                Point MousePosition() => Window.PointToScreen(Mouse.GetPosition(Window));
                thumb.DragStarted += (_, _) =>
                {
                    _service.BeginMove();
                    start = MousePosition();
                    (x, y, width, height, scale) = (Window.Left, Window.Top, Window.ActualWidth, Window.ActualHeight, Design.Scale);
                };
                thumb.DragDelta += (_, _) =>
                {
                    var delta = MousePosition() - start;
                    var dpi = VisualTreeHelper.GetDpi(Window);
                    double dx = delta.X / dpi.DpiScaleX, dy = delta.Y / dpi.DpiScaleY;
                    if (move)
                    {
                        double left = x + dx, top = y + dy;
                        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
                        {
                            var b = Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(Window).Handle).WorkingArea;
                            left = Snap(left, width, b.Left / dpi.DpiScaleX, b.Right / dpi.DpiScaleX, true);
                            top = Snap(top, height, b.Top / dpi.DpiScaleY, b.Bottom / dpi.DpiScaleY, false);
                        }
                        MoveTo(left, top);
                        dimensions.Text = $"{left:0}, {top:0}";
                        dimensions.Visibility = Visibility.Visible;
                        return;
                    }
                    double factor = 1 + (Math.Abs(h * dx) >= Math.Abs(v * dy) ? h * dx / width : v * dy / height);
                    if (Resizable)
                    {
                        bool ratio = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
                        Window.Width = Math.Clamp(ratio ? width * factor : width + h * dx, Window.MinWidth, 4096);
                        Window.Height = Math.Clamp(ratio ? height * factor : height + v * dy, Window.MinHeight, 2160);
                    }
                    else
                    {
                        Design.Scale = Math.Clamp(scale * factor, .35, 3);
                        _scale.ScaleX = _scale.ScaleY = Design.Scale;
                    }
                    Window.UpdateLayout();
                    dimensions.Text = $"{Window.ActualWidth:0} × {Window.ActualHeight:0}";
                    dimensions.Visibility = Visibility.Visible;
                    if (h < 0) Window.Left = x + width - Window.ActualWidth;
                    if (v < 0) Window.Top = y + height - Window.ActualHeight;
                };
                thumb.DragCompleted += (_, _) =>
                {
                    dimensions.Visibility = Visibility.Collapsed;
                    FinishMove();
                };
                if (!move) thumb.MouseDoubleClick += (_, e) =>
                {
                    _service.BeginMove();
                    Design.Scale = 100 / Options.BaseSizePercent(Kind);
                    if (Resizable) (Window.Width, Window.Height) = Kind == WidgetKind.Notes ? (220, 160) : (300, 130);
                    Sync();
                    WidgetWindowHelper.ScheduleWidgetPositionSave(Window);
                    e.Handled = true;
                };
            }
        return grid;
    }

    private double Snap(double value, double size, double min, double max, bool horizontal)
    {
        double best = 7, target = Math.Round(value / 8) * 8;
        void Consider(double edge)
        {
            double gap = Math.Abs(edge - value);
            if (gap < best) { best = gap; target = edge; }
        }
        Consider(min);
        Consider(max - size);
        foreach (var f in _service.Frames)
        {
            if (f == this || (Design.Group.Length > 0 && Design.Group == f.Design.Group)) continue;
            var w = f.Window;
            double a = horizontal ? w.Left : w.Top, b = a + (horizontal ? w.ActualWidth : w.ActualHeight);
            Consider(a); Consider(b - size); Consider(a - size - 8); Consider(b + 8);
        }
        return target;
    }
}
