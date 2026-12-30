using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using MorpheX.Widgets;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;
using Color = System.Windows.Media.Color;
using System.Windows.Media;
using MorpheX.Core.Configuration;
using ComboBox = System.Windows.Controls.ComboBox;
using Panel = System.Windows.Controls.Panel;
using K = MorpheX.Core.Configuration.WidgetKind;

namespace MorpheX;

public partial class WidgetsPage
{
    private void Options(Panel panel, string label, int selected, Action<int> apply, params string[] choices)
    {
        var input = new ComboBox { ItemsSource = choices, SelectedIndex = selected };
        input.SelectionChanged += (_, _) =>
        {
            if (_building || input.SelectedIndex < 0) return;
            apply(input.SelectedIndex);
            Changed();
        };
        Field(panel, label, input);
    }

    // Palette indices are stored in profiles. In particular, the weekday and clock
    // have a different order for the last four colors.
    private void AddPalette(Panel fields, WidgetSettings w, WidgetDesign d)
    {
        (int, Action<int>, string[]) palette = _kind switch
        {
            K.Clock => (w.ClockColorMode, v => w.ClockColorMode = v, ["Slate", "Cyan", "Mint", "Violet", "Orange", "Gold", "Lavender", "Rose", "Sky", "Red"]),
            K.Day => (w.DayColorMode, v => w.DayColorMode = v, ["Slate", "Cyan", "Mint", "Violet", "Orange", "Gold", "Rose", "Red", "Lavender", "Sky"]),
            K.Media => (w.VisualizerColorMode, v => w.VisualizerColorMode = v, ["Cyan", "Violet", "Mint", "Orange", "Lavender", "Rose"]),
            K.SystemMonitor => (w.SysMonColorMode, v => w.SysMonColorMode = v, ["Cyan", "Mint", "Violet", "Orange", "Lavender", "Rose"]),
            K.Weather => (w.WeatherColorMode, v => w.WeatherColorMode = v, ["Cyan", "Mint", "Orange", "Violet", "Slate"]),
            K.Notes => (w.NotesColorMode, v => w.NotesColorMode = v, ["Cyan", "Mint", "Violet", "Orange", "Yellow"]),
            K.Quote => (w.QuoteColorMode, v => w.QuoteColorMode = v, ["Cyan", "Mint", "Violet", "Orange", "Rose"]),
            K.Calendar => (w.CalendarColorMode, v => w.CalendarColorMode = v, ["Cyan", "Mint", "Violet", "Orange", "Rose"]),
            _ => throw new InvalidOperationException("Widget has no palette.")
        };
        var (index, set, names) = palette;
        var colors = new ObservableCollection<WidgetSwatch>(names.Prepend("Follow theme").Select(name => new WidgetSwatch
        {
            Label = name,
            Color = (SolidColorBrush)new System.Windows.Media.BrushConverter().ConvertFromString(name switch
            {
                "Cyan" => "#38BDF8", "Mint" => "#4ADE80", "Violet" => "#C084FC", "Orange" => "#FB923C",
                "Lavender" => "#A78BFA", "Rose" => "#FB7185", "Slate" => "#94A3B8", "Gold" => "#FBBF24",
                "Sky" => "#89B4FA", "Red" => "#F43F5E", "Yellow" => "#FEF08A", _ => "#FFFFFF"
            })!
        }));
        int count = colors.Count;
        string shown = "";
        var picker = new ComboBox { ItemsSource = colors, SelectedIndex = index < count ? index : 0 };
        picker.SelectionChanged += (_, _) =>
        {
            if (_building || picker.SelectedIndex < 0 || picker.SelectedIndex >= count) return;
            index = picker.SelectedIndex;
            set(index);
            // A custom color would otherwise keep hiding the color chosen here.
            d.Ink = "";
            d.AutoContrast = false;
            _building = true;
            try { _syncCustomColor?.Invoke(); }
            finally { _building = false; }
            Changed();
        };
        // List a custom color only while one is in use.
        _syncPalette = () =>
        {
            string label = d.AutoContrast ? "Match wallpaper" : WidgetStyles.ParseColor(d.Ink, out var ink) ? "Custom" : "";
            if (shown == label + d.Ink) return;
            shown = label + d.Ink;
            bool building = _building;
            _building = true;
            if (label.Length == 0) picker.SelectedIndex = index < count ? index : 0;
            else
            {
                var swatch = new WidgetSwatch { Label = label,
                    Color = d.AutoContrast ? System.Windows.Media.Brushes.Transparent : new SolidColorBrush(ink) };
                if (colors.Count > count) colors[count] = swatch; else colors.Add(swatch);
                picker.SelectedIndex = count;
            }
            if (label.Length == 0 && colors.Count > count) colors.RemoveAt(count);
            _building = building;
        };
        Field(fields, _kind == K.Weather ? "Temperature color" : "Color", picker);
    }

    private Action? _syncPalette;
    private Action? _syncCustomColor;
    private Action? _syncBackground;

    private void AddWidgetStyles(WidgetDesign d, WidgetSettings w)
    {
        // Each widget keeps its own selection. Preserve the existing visualizer IDs.
        (string Name, string Example)[] choices = _kind switch
        {
            K.SystemMonitor => [("Rings", "◔  42%"), ("Bars", "━━━ ──"), ("Trends", "╱╲╱╲╱"), ("Numbers", "42%")],
            K.Weather => [("Classic", "☀  24°"), ("Stacked", "☀\n24°"), ("Type", "24°"), ("Strip", "24°  Sunny")],
            K.Media => [("Equalizer", "▂▅▇▃▆"), ("Mirrored", "▸ ◀ ▸"), ("Waveform", "∿∿∿")],
            K.Calendar => [("Month", "▦"), ("Week", "M  T  W  T  F"), ("Agenda", "Mon, Mar 2")],
            K.Day => [("Classic", "MONDAY"), ("Alternating", "M O N"), ("Underline", "M̲O̲N̲"), ("Boxed", "[ M ] [ O ]")],
            K.Quote => [("Classic", "“  Abc  ”"), ("Minimal", "Abc"), ("Editorial", "“  Abc")],
            K.Notes => [("Classic", "Notes"), ("Plain", "Aa"), ("Mono", "A_"), ("Handwritten", "Abc")],
            K.Tasks => [("Checklist", "✓  Task"), ("Compact", "✓ Task"), ("Two columns", "✓ A   ✓ B")],
            K.Launcher => [("List", "Apps"), ("Dock", "A  B  C"), ("Grid", "▦")],
            K.Photos => [("Landscape", "▭"), ("Square", "□"), ("Portrait", "▯"), ("Fit image", "⤢")],
            K.Focus => [("Classic", "25:00"), ("Progress", "25:00 ━"), ("Minimal", "25:00")],
            K.Countdown => [("Classic", "2d  04:15"), ("Stacked", "2 days\n04:15"), ("Days", "2 days")],
            K.Network => [("Inline", "↓ 12  ↑ 2"), ("Stacked", "↓ 12\n↑ 2"), ("Compact", "↓12 ↑2")],
            K.Battery => [("Classic", "76%"), ("Gauge", "▰▰▰▱"), ("Minimal", "76%")],
            _ => []
        };
        if (choices.Length == 0) return;
        var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = choices.Length, Margin = new Thickness(0, 0, 0, 6) };
        StyleOptions.Children.Add(row);
        int selected = _kind == K.Media ? w.VisualizerStyle : d.StyleIndex;
        void Highlight()
        {
            for (int n = 0; n < row.Children.Count; n++)
            {
                var button = (Button)row.Children[n];
                button.SetResourceReference(Button.BorderBrushProperty, n == selected ? "MxAccentBrush" : "CardStrokeColorDefaultBrush");
                button.SetResourceReference(Button.BackgroundProperty, n == selected ? "MxAccentSubtleBrush" : "CardBackgroundFillColorDefaultBrush");
                button.BorderThickness = new Thickness(n == selected ? 2 : 1);
                System.Windows.Automation.AutomationProperties.SetItemStatus(button, n == selected ? "Selected" : "");
            }
        }
        for (int n = 0; n < choices.Length; n++)
        {
            int index = n;
            var box = new StackPanel();
            var specimen = new TextBlock { Text = choices[n].Example, TextAlignment = TextAlignment.Center,
                FontSize = choices[n].Example.Contains('\n') ? 14 : 18, VerticalAlignment = VerticalAlignment.Center };
            if (_kind == K.Notes && n >= 2) specimen.FontFamily = new System.Windows.Media.FontFamily(n == 2 ? "Consolas" : "Segoe Print");
            FrameworkElement illustration = specimen;
            if (_kind == K.SystemMonitor)
            {
                var ink = (System.Windows.Media.Brush)FindResource("TextFillColorPrimaryBrush");
                var preview = new Grid { Width = 78, Height = 38 };
                if (index == 0)
                {
                    preview.Children.Add(new System.Windows.Shapes.Ellipse { Width = 38, Stroke = ink, Opacity = .18, StrokeThickness = 3 });
                    preview.Children.Add(new System.Windows.Shapes.Ellipse { Width = 38, Stroke = ink, StrokeThickness = 3,
                        StrokeDashArray = new DoubleCollection { 15.4, 50 }, StrokeDashCap = PenLineCap.Round,
                        RenderTransformOrigin = new System.Windows.Point(.5, .5), RenderTransform = new RotateTransform(-90) });
                }
                else if (index == 1)
                {
                    var track = new Border { Height = 5, CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Bottom,
                        Background = ink, Opacity = .18 };
                    preview.Children.Add(track);
                    preview.Children.Add(new Border { Width = 33, Height = 5, Background = ink, CornerRadius = new CornerRadius(3),
                        HorizontalAlignment = System.Windows.HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom });
                }
                else if (index == 2)
                    preview.Children.Add(new System.Windows.Shapes.Polyline { Stroke = ink, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round,
                        Points = new PointCollection { new(1, 35), new(13, 32), new(22, 36), new(36, 23), new(48, 34), new(60, 29), new(77, 31) } });
                preview.Children.Add(new TextBlock { Text = "42%", FontSize = index == 0 ? 11 : index == 3 ? 22 : 15, Foreground = ink,
                    TextAlignment = TextAlignment.Center, VerticalAlignment = index is 1 or 2 ? VerticalAlignment.Top : VerticalAlignment.Center });
                illustration = preview;
            }
            box.Children.Add(new Border { Height = 44, Child = illustration });
            box.Children.Add(new TextBlock { Text = choices[n].Name, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, FontSize = 13, FontWeight = FontWeights.SemiBold });
            var button = new Button { Content = box, HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
                HorizontalContentAlignment = System.Windows.HorizontalAlignment.Center, Padding = new Thickness(3, 5, 3, 8), Margin = new Thickness(0, 0, 7, 0) };
            System.Windows.Automation.AutomationProperties.SetName(button, choices[n].Name);
            button.Click += (_, _) =>
            {
                selected = index;
                if (_kind == K.Media) w.VisualizerStyle = index;
                else d.StyleIndex = index;
                Highlight();
                Changed();
            };
            row.Children.Add(button);
        }
        Highlight();
    }

    private void AddColors(WidgetSettings w, WidgetDesign d)
    {
        _syncCustomColor = null;
        if (_kind is K.Tasks or K.Launcher or K.Photos) return;
        var fields = Section(Advanced, "Colors");
        if (_kind >= K.Focus)
        {
            Input(fields, "Value color (#RRGGBB)", d.Ink, v => d.Ink = v.Trim());
            return;
        }
        if (_kind is not (K.Media or K.Calendar))
        {
            bool text = _kind is K.Clock or K.Day or K.Quote;
            var contrast = text ? Toggle(fields, "Match wallpaper contrast", d.AutoContrast, v => d.AutoContrast = v) : null;
            var ink = Input(fields, "Custom color (#RRGGBB)", d.Ink, v => d.Ink = v.Trim(), limit: 7);
            if (text) Input(fields, "Gradient end", d.Gradient, v => d.Gradient = v.Trim());
            _syncCustomColor = () =>
            {
                ink.Text = d.Ink;
                if (contrast != null) contrast.IsChecked = d.AutoContrast;
            };
        }
        void Opacity(double value, Action<double> apply) =>
            Range(fields, "Widget opacity (%)", 100 * value, 20, 100, 1, v => apply(v / 100));
        switch (_kind)
        {
            case K.Clock:
                Opacity(w.ClockOpacity, v => w.ClockOpacity = v);
                Toggle(fields, "Neon glow", w.ClockGlow, v => w.ClockGlow = v);
                Range(fields, "Outline", d.Outline, 0, 4, .25, v => d.Outline = v);
                Range(fields, "Shadow", d.Shadow, 0, 25, 1, v => d.Shadow = v);
                break;
            case K.Day:
                Opacity(w.DayOpacity, v => w.DayOpacity = v);
                Toggle(fields, "Neon glow", w.DayGlow, v => w.DayGlow = v);
                break;
            case K.SystemMonitor:
                Opacity(w.SysMonOpacity, v => w.SysMonOpacity = v);
                Toggle(fields, "Neon glow", w.SysMonGlow, v => w.SysMonGlow = v);
                break;
            case K.Media:
                Opacity(w.VisualizerOpacity, v => w.VisualizerOpacity = v);
                Toggle(fields, "Neon glow", w.VisualizerGlow, v => w.VisualizerGlow = v);
                break;
            case K.Calendar: Opacity(w.CalendarOpacity, v => w.CalendarOpacity = v); break;
            case K.Notes: Opacity(w.NotesOpacity, v => w.NotesOpacity = v); break;
            case K.Quote: Opacity(w.QuoteOpacity, v => w.QuoteOpacity = v); break;
            case K.Weather: Opacity(w.WeatherOpacity, v => w.WeatherOpacity = v); break;
        }
    }

    private void SetBackground(WidgetSettings w, WidgetDesign d, bool show)
    {
        switch (_kind)
        {
            case K.Clock: w.ClockShowBackground = show; break;
            case K.Day: w.DayShowBackground = show; break;
            case K.Quote: w.QuoteShowBackground = show; break;
            case K.Weather: w.WeatherShowBackground = show; break;
            case K.Notes: w.NotesShowBackground = show; break;
            case K.Calendar: w.CalendarShowBackground = show; break;
            case K.Media: w.MediaShowBackground = show; break;
            case K.SystemMonitor: w.SysMonShowBackground = show; break;
            default: d.HidePanel = !show; break;
        }
    }

    private void AddBackground(WidgetSettings w, WidgetDesign d)
    {
        var fields = Section(Advanced, "Background");
        var off = new TextBlock { Text = "Turn on Show background to change these options.", TextWrapping = TextWrapping.Wrap };
        off.SetResourceReference(StyleProperty, "SettingDescriptionStyle");
        fields.Children.Add(off);
        var panel = new StackPanel();
        fields.Children.Add(panel);
        _syncBackground = () =>
        {
            bool visible = WidgetStyles.ShowPanel(w, _kind);
            panel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            off.Visibility = visible ? Visibility.Collapsed : Visibility.Visible;
        };
        _syncBackground();

        var swatches = new WrapPanel();
        Field(panel, "Color", swatches);
        var first = new TextBox { MaxLength = 7, Text = d.PanelColor, MinHeight = 32, ToolTip = "Clear for the default background" };
        var last = new TextBox { MaxLength = 7, Text = d.PanelEnd, MinHeight = 32, ToolTip = "Clear for a solid background" };
        Field(panel, "Custom color (#RRGGBB)", first);
        Field(panel, "Gradient end (optional)", last);
        var hint = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 2, 0, 6) };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "MxSecondaryBrush");
        panel.Children.Add(hint);
        bool picking = false;
        void Apply()
        {
            if (picking) return;
            string start = first.Text.Trim(), end = last.Text.Trim();
            bool valid = (start == "" || WidgetStyles.ParseColor(start, out _)) &&
                         (end == "" || start != "" && WidgetStyles.ParseColor(end, out _));
            hint.Text = !valid ? "Enter a color such as #253048 before adding a gradient."
                : start == "" ? (_kind == K.Weather ? "Follows the weather and widget theme." : "Follows the widget theme.")
                : "Leave the gradient end blank for a solid color.";
            if (!valid || d.PanelColor == start && d.PanelEnd == end) return;
            d.PanelColor = start;
            d.PanelEnd = end;
            Changed();
        }
        first.TextChanged += (_, _) => Apply();
        last.TextChanged += (_, _) => Apply();
        void Swatch(string name, string hex, string end = "")
        {
            var button = new Button { Content = name, Margin = new Thickness(0, 0, 6, 4), MinWidth = 32, Height = 32,
                ToolTip = name, Padding = new Thickness(5, 3, 5, 3) };
            System.Windows.Automation.AutomationProperties.SetName(button, name);
            if (WidgetStyles.ParseColor(hex, out var color))
                button.Content = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10),
                    BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(72, 128, 128, 128)),
                    Background = WidgetStyles.ParseColor(end, out var other) ? new LinearGradientBrush(color, other, 45) : new SolidColorBrush(color) };
            button.Click += (_, _) =>
            {
                picking = true;
                first.Text = hex;
                last.Text = end;
                picking = false;
                Apply();
            };
            swatches.Children.Add(button);
        }
        Swatch("Auto", "");
        Swatch("Graphite", "#1D2027");
        Swatch("Ivory", "#FFF8EB");
        Swatch("Midnight", "#0F1B36");
        Swatch("Pine", "#103F38");
        Swatch("Lavender", "#DFD6FC");
        Swatch("Blush", "#FFDADD");
        Swatch("Aurora", "#142244", "#553976");
        Swatch("Lagoon", "#0E3746", "#135C5E");
        Apply();
        Range(panel, "Background opacity (%)", 100 * d.PanelOpacity, 0, 100, 1, v => d.PanelOpacity = v / 100);
        Range(panel, "Corner radius", d.Radius, 0, 60, 1, v => d.Radius = v);
        Toggle(panel, "Show border", d.PanelBorder, v => d.PanelBorder = v);
    }
}
