using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using MorpheX.Core.Configuration;
using Color = System.Windows.Media.Color;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using FontFamily = System.Windows.Media.FontFamily;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;

namespace MorpheX.Widgets;

// Shared by the desktop, the gallery and the editor. Only changed digits are redrawn.
internal sealed class ClockFace : StackPanel
{
    private readonly Digits _hours = new(), _minutes = new();
    private readonly TextBlock _date = new();
    private readonly StackPanel _rows = new();
    private readonly Grid _dial = new();
    private readonly System.Windows.Shapes.Path _arc = new() { Stretch = Stretch.Fill };
    private readonly System.Windows.Shapes.Ellipse _ring = new();
    private System.Windows.Shapes.Ellipse? _track;
    private int _ringMinute = -1;
    private WidgetSettings _options = null!;
    private WidgetDesign _style = null!;
    private TimeZoneInfo? _zone;

    public ClockFace()
    {
        _dial.Children.Add(_ring);
        _dial.Children.Add(_rows);
        _rows.HorizontalAlignment = HorizontalAlignment.Center;
        _rows.VerticalAlignment = VerticalAlignment.Center;
        _rows.Children.Add(_hours);
        _rows.Children.Add(_minutes);
        _arc.Data = Geometry.Parse("M0,24 Q50,-24 100,24");
        _arc.HorizontalAlignment = HorizontalAlignment.Center;
        _date.TextAlignment = TextAlignment.Center;
    }

    public void Configure(WidgetSettings settings, double size, Brush ink, Brush secondary, DateTime now)
    {
        _options = settings;
        var s = _style = settings.Design(WidgetKind.Clock);
        _zone = null;
        if (!string.IsNullOrEmpty(s.TimeZone))
            try { _zone = TimeZoneInfo.FindSystemTimeZoneById(s.TimeZone); }
            catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException) { }

        bool stacked = s.Layout == ClockLayout.Stacked || s.Vertical;
        bool ring = s.Layout == ClockLayout.Ring;
        bool flip = s.Layout == ClockLayout.Flip;
        _rows.Orientation = stacked ? Orientation.Vertical : Orientation.Horizontal;
        var font = WidgetFonts.Face(s.Font, WidgetFonts.Resolve(WidgetFonts.Clock, settings.ClockFontMode), requireTime: true);
        var weight = FontWeight.FromOpenTypeWeight(s.Weight is >= 100 and <= 950 ? s.Weight : 300);
        bool lightCard = WidgetStyles.LightCard(settings, WidgetKind.Clock) && settings.ClockShowBackground;
        var brush = WidgetFonts.Ink(s, ink);
        if (flip && string.IsNullOrEmpty(s.Ink) && string.IsNullOrEmpty(s.Gradient))
            brush = lightCard || settings.ClockColorMode == 0 ? Brushes.White : ink;
        double scale = ring ? size * .63 : size;
        _hours.Configure(font, weight, scale, brush, s, flip);
        _minutes.Configure(WidgetFonts.Face(s.MinuteFont, font, requireTime: true), weight, scale, brush, s, flip);
        _minutes.Margin = stacked ? new Thickness(0, -size * .14 + s.LineGap, 0, 0)
            : new Thickness(flip ? size * .06 : 0, 0, 0, 0);
        _minutes.Opacity = Math.Clamp(s.MinuteOpacity, .05, 1);
        _minutes.OpacityMask = s.Layout == ClockLayout.Stacked
            ? new LinearGradientBrush(Colors.White, Color.FromArgb(lightCard ? (byte)130 : (byte)48, 255, 255, 255), 90) : null;
        if (ring && _track == null)
        {
            _track = new System.Windows.Shapes.Ellipse { Opacity = .22 };
            _dial.Children.Insert(0, _track);
            _ring.RenderTransformOrigin = new Point(.5, .5);
            _ring.RenderTransform = new RotateTransform(-90);
        }
        _ring.Visibility = ring ? Visibility.Visible : Visibility.Collapsed;
        if (_track != null) _track.Visibility = _ring.Visibility;
        _ringMinute = -1;
        _ring.Width = _ring.Height = ring ? size * (settings.ClockShowSeconds ? 4.2 : 3.2) : 0;
        _ring.Stroke = _arc.Stroke = string.IsNullOrEmpty(s.Ink) ? (lightCard ? Brushes.Teal : Brushes.Turquoise) : brush;
        _ring.StrokeThickness = _arc.StrokeThickness = Math.Max(1, size / 32);
        if (ring && _track != null)
        {
            _track.Stroke = _ring.Stroke;
            _track.Width = _track.Height = _ring.Width;
            _track.StrokeThickness = _ring.StrokeThickness;
        }
        _arc.Height = size * .28;
        _arc.Width = size * 1.52;
        _arc.Margin = new Thickness(0, -size * .22, 0, 0);
        _date.FontFamily = WidgetFonts.Face(s.DateFont, new FontFamily("Segoe UI"));
        _date.FontSize = Math.Max(10, size * (s.Layout == ClockLayout.Editorial ? .36 : .2));
        _date.Foreground = string.IsNullOrEmpty(s.Ink) && !s.AutoContrast ? secondary : brush;
        _date.Opacity = Math.Clamp(s.DateOpacity, .05, 1);
        _date.Margin = new Thickness(0, s.LineGap + (s.Layout == ClockLayout.Stacked ? -size * .17 : 0), 0, 0);
        _date.Visibility = settings.ClockShowDate ? Visibility.Visible : Visibility.Collapsed;
        var align = settings.ClockTextAlignment switch { 1 => HorizontalAlignment.Center, 2 => HorizontalAlignment.Right, _ => HorizontalAlignment.Left };
        _date.HorizontalAlignment = stacked || ring ? HorizontalAlignment.Center : align;
        _dial.HorizontalAlignment = stacked || ring ? HorizontalAlignment.Center : align;
        Children.Clear();
        bool top = s.Layout is ClockLayout.Editorial or ClockLayout.Horizon;
        if (top) Children.Add(_date);
        Children.Add(_dial);
        if (s.Layout == ClockLayout.Stacked) Children.Add(_arc);
        if (!top) Children.Add(_date);
        Update(now);
    }

    public void Update(DateTime now)
    {
        var s = _style;
        if (_zone != null) now = TimeZoneInfo.ConvertTime(now, _zone);
        // Show progress through the hour without a second timer or a continuous animation.
        if (s.Layout == ClockLayout.Ring && _ringMinute != now.Minute)
        {
            _ringMinute = now.Minute;
            double length = Math.PI * (_ring.Width - _ring.StrokeThickness) / _ring.StrokeThickness;
            _ring.StrokeDashArray = new DoubleCollection { length * now.Minute / 60, length };
        }
        bool military = _options.ClockIs24Hour;
        int hour = military ? now.Hour : (now.Hour + 11) % 12 + 1;
        string separator = s.Vertical || s.Layout is ClockLayout.Stacked or ClockLayout.Flip ? "" : s.Separator;
        _hours.Set(hour.ToString(s.PadHours ? "00" : "0") + separator);
        _minutes.Set(now.ToString("mm") + (_options.ClockShowSeconds ? s.Separator + now.ToString("ss") : "")
            + (military ? "" : " " + now.ToString("tt")));
        if (!_options.ClockShowDate) return;
        var format = string.IsNullOrWhiteSpace(s.DateFormat) ? "dddd, MMMM d" : s.DateFormat;
        string date;
        try { date = now.ToString(format); }
        catch (FormatException) { date = now.ToString("D"); }
        if (s.Layout == ClockLayout.Horizon) date = string.Join("  ", date.ToUpper().ToCharArray());
        if (_date.Text != date) _date.Text = date;
    }

    private sealed class Digits : FrameworkElement
    {
        private string _value = "";
        private Typeface _face = null!;
        private Brush _ink = null!;
        private double _size, _space, _outline;
        private bool _flip;
        private readonly List<(FormattedText Text, double X)> _runs = [];
        private Size _bounds;

        public void Configure(FontFamily family, FontWeight weight, double size, Brush ink, WidgetDesign style, bool flip)
        {
            _face = new Typeface(family, FontStyles.Normal, weight, FontStretches.Normal);
            _size = size;
            _ink = ink;
            _space = Math.Clamp(style.Tracking ?? 0, 0, 1) * size;
            _outline = Math.Clamp(style.Outline, 0, 4);
            _flip = flip;
            _value = "";
        }

        public void Set(string value)
        {
            if (_value == value) return;
            if (_flip && _value.Length > 0 && IsVisible && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast)
            {
                if (RenderTransform is not ScaleTransform)
                {
                    RenderTransformOrigin = new Point(.5, .5);
                    RenderTransform = new ScaleTransform();
                }
                ((ScaleTransform)RenderTransform).BeginAnimation(ScaleTransform.ScaleYProperty,
                    new DoubleAnimation(.36, 1, TimeSpan.FromMilliseconds(150))
                    {
                        EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
                        FillBehavior = FillBehavior.Stop
                    });
            }
            _value = value;
            _runs.Clear();
            double x = _flip ? _size * .14 : _outline;
            double height = 0;
            void Add(string part)
            {
                var text = new FormattedText(part, CultureInfo.CurrentCulture, System.Windows.FlowDirection.LeftToRight,
                    _face, _size, _ink, VisualTreeHelper.GetDpi(this).PixelsPerDip);
                _runs.Add((text, x));
                x += text.WidthIncludingTrailingWhitespace + _space;
                height = Math.Max(height, text.Height);
            }
            if (_space == 0) Add(value);
            else foreach (var c in value) Add(c.ToString());
            _bounds = new Size(x + (_flip ? _size * .14 : _outline), height + 2 * _outline);
            InvalidateMeasure();
            InvalidateVisual();
        }

        protected override Size MeasureOverride(Size availableSize) => _bounds;

        protected override void OnRender(DrawingContext dc)
        {
            if (_flip) dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(218, 20, 21, 25)),
                null, new Rect(RenderSize), 8, 8);
            foreach (var run in _runs)
            {
                var origin = new Point(run.X, _outline);
                if (_outline > 0) dc.DrawGeometry(null, new System.Windows.Media.Pen(Brushes.Black, _outline * 2), run.Text.BuildGeometry(origin));
                dc.DrawText(run.Text, origin);
            }
            if (_flip) dc.DrawLine(new System.Windows.Media.Pen(Brushes.Black, 2), new Point(0, ActualHeight / 2), new Point(ActualWidth, ActualHeight / 2));
        }
    }
}
