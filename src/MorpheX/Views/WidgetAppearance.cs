using System.Windows.Controls;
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
    private void AddPalette(WidgetSettings w)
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
        var colors = names.Prepend("Follow theme").Select(name => new WidgetSwatch
        {
            Label = name,
            Color = (SolidColorBrush)new System.Windows.Media.BrushConverter().ConvertFromString(name switch
            {
                "Cyan" => "#38BDF8", "Mint" => "#4ADE80", "Violet" => "#C084FC", "Orange" => "#FB923C",
                "Lavender" => "#A78BFA", "Rose" => "#FB7185", "Slate" => "#94A3B8", "Gold" => "#FBBF24",
                "Sky" => "#89B4FA", "Red" => "#F43F5E", "Yellow" => "#FEF08A", _ => "#FFFFFF"
            })!
        }).ToList();
        var picker = new ComboBox { ItemsSource = colors, SelectedIndex = index < colors.Count ? index : 0 };
        picker.SelectionChanged += (_, _) =>
        {
            if (_building || picker.SelectedIndex < 0) return;
            set(picker.SelectedIndex);
            Changed();
        };
        Field(Advanced, _kind == K.Weather ? "Temperature color" : "Palette", picker);
    }

    private void AddAppearance(WidgetSettings w, WidgetDesign d)
    {
        Heading(Advanced, "Appearance");
        if (_kind >= K.Focus)
        {
            if (_kind is K.Focus or K.Countdown or K.Network or K.Battery)
                Input(Advanced, "Value color (#RRGGBB)", d.Ink, v => d.Ink = v.Trim());
            CardStyle(d);
            return;
        }
        if (_kind is not (K.Clock or K.Day or K.Quote)) AddPalette(w);
        void Surface(bool background, Action<bool> setBackground, double opacity, Action<double> setOpacity)
        {
            Toggle(Advanced, "Show background", background, setBackground);
            Range(Advanced, "Widget opacity (%)", 100 * opacity, 20, 100, 1, v => setOpacity(v / 100));
        }
        switch (_kind)
        {
            case K.Clock:
                Surface(w.ClockShowBackground, v => w.ClockShowBackground = v, w.ClockOpacity, v => w.ClockOpacity = v);
                CardStyle(d);
                Toggle(Advanced, "Neon glow", w.ClockGlow, v => w.ClockGlow = v);
                Range(Advanced, "Outline", d.Outline, 0, 4, .25, v => d.Outline = v);
                Range(Advanced, "Shadow", d.Shadow, 0, 25, 1, v => d.Shadow = v);
                break;
            case K.Day:
                Surface(w.DayShowBackground, v => w.DayShowBackground = v, w.DayOpacity, v => w.DayOpacity = v);
                Toggle(Advanced, "Neon glow", w.DayGlow, v => w.DayGlow = v);
                break;
            case K.SystemMonitor:
                Surface(w.SysMonShowBackground, v => w.SysMonShowBackground = v, w.SysMonOpacity, v => w.SysMonOpacity = v);
                Toggle(Advanced, "Neon glow", w.SysMonGlow, v => w.SysMonGlow = v);
                break;
            case K.Media:
                Surface(w.MediaShowBackground, v => w.MediaShowBackground = v, w.VisualizerOpacity, v => w.VisualizerOpacity = v);
                Toggle(Advanced, "Neon glow", w.VisualizerGlow, v => w.VisualizerGlow = v);
                break;
            case K.Calendar:
                Surface(w.CalendarShowBackground, v => w.CalendarShowBackground = v, w.CalendarOpacity, v => w.CalendarOpacity = v);
                break;
            case K.Notes:
                Surface(w.NotesShowBackground, v => w.NotesShowBackground = v, w.NotesOpacity, v => w.NotesOpacity = v);
                break;
            case K.Quote:
                Surface(w.QuoteShowBackground, v => w.QuoteShowBackground = v, w.QuoteOpacity, v => w.QuoteOpacity = v);
                break;
            case K.Weather:
                Surface(w.WeatherShowBackground, v => w.WeatherShowBackground = v, w.WeatherOpacity, v => w.WeatherOpacity = v);
                break;
        }
    }

    private void CardStyle(WidgetDesign d)
    {
        Range(Advanced, "Corner radius", d.Radius, 0, 50, 1, v => d.Radius = v);
        Range(Advanced, "Background opacity (%)", 100 * d.PanelOpacity, 0, 100, 1, v => d.PanelOpacity = v / 100);
    }
}
