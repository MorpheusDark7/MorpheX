using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using MorpheX.Core.Configuration;
using MorpheX.Views;
using MorpheX.Widgets;
using SymbolIcon = Wpf.Ui.Controls.SymbolIcon;
using SymbolRegular = Wpf.Ui.Controls.SymbolRegular;
using K = MorpheX.Core.Configuration.WidgetKind;
using Button = Wpf.Ui.Controls.Button;
using Panel = System.Windows.Controls.Panel;

namespace MorpheX;

public partial class WidgetsPage
{
    private readonly Dictionary<(K Kind, string Title), bool> _expanded = [];
    private readonly Dictionary<string, ToggleButton> _sections = [];
    internal ToggleButton SectionToggle(string title) => _sections[title];

    private StackPanel Section(Panel parent, string title)
    {
        var body = new StackPanel();
        parent.Children.Add(SectionHeader(title, body));
        parent.Children.Add(body);
        return body;
    }

    private Border SectionHeader(string title, FrameworkElement body)
    {
        var key = (_kind, title);
        var toggle = new ToggleButton
        {
            Content = title,
            IsChecked = _expanded.GetValueOrDefault(key, title is "Style" or "Clock style" or "Typeface"),
            Style = (Style)FindResource("SectionToggle")
        };
        AutomationProperties.SetName(toggle, title);
        _sections[title] = toggle;
        var reset = new Button
        {
            Icon = new SymbolIcon(SymbolRegular.ArrowReset24), ToolTip = "Reset this section",
            Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(7),
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(reset, "Reset " + title);
        reset.Click += (_, _) =>
        {
            if (!ModernDialogWindow.Confirm("Widget settings", $"Reset {title.ToLowerInvariant()}?",
                "Restore the defaults for this section of the selected widget. Any custom values in this section will be cleared.",
                "Reset", "Cancel", owner: Window.GetWindow(this))) return;
            ResetSection(title);
            OpenEditor(_kind, _copy);
            Changed();
            _sections[title].Focus();
        };
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(reset, 1);
        row.Children.Add(toggle);
        row.Children.Add(reset);
        var header = new Border { Child = row, Style = (Style)FindResource("SectionSurface"),
            Padding = new Thickness(0), Margin = new Thickness(0, 14, 0, 0) };
        void Update()
        {
            bool open = toggle.IsChecked == true;
            body.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            reset.Visibility = open && title != "Location" ? Visibility.Visible : Visibility.Collapsed;
            header.Margin = new Thickness(0, 14, 0, open ? 10 : 0);
            AutomationProperties.SetItemStatus(toggle, open ? "Expanded" : "Collapsed");
        }
        void ToggleChanged(object sender, RoutedEventArgs e)
        {
            _expanded[key] = toggle.IsChecked == true;
            Update();
            RefreshSummaries();
        }
        toggle.Checked += ToggleChanged;
        toggle.Unchecked += ToggleChanged;
        Update();
        return header;
    }

    private void RefreshSummaries()
    {
        var d = Design;
        var w = Selected;
        foreach (var (title, toggle) in _sections)
        {
            if (toggle.IsChecked == true) continue;
            toggle.Tag = title switch
            {
                "Clock style" => d.Layout.ToString(),
                "Style" => _styleName,
                "Location" => w.WeatherLocationName,
                "Typeface" => FontStatus.Text,
                "Lettering" => d.Weight == 0 ? "Default weight" : $"Weight {d.Weight}",
                "Text color" => d.AutoContrast ? "Automatic contrast" : d.Ink.Length > 0 ? d.Ink : "Palette",
                "Time and date" => (w.ClockIs24Hour ? "24-hour" : "12-hour") + (w.ClockShowDate ? " · Date" : ""),
                "Minutes and date" => $"Opacity {d.MinuteOpacity:P0} · {d.DateOpacity:P0}",
                "Weekday text" => w.DayUseCustomText ? "Custom text" : "Day name",
                "Forecast" => (w.WeatherUseFahrenheit ? "°F" : "°C") + (d.Compact ? " · Compact" : ""),
                "Readings" => w.SysMonOrientation switch { 1 => "Column", 2 => "Grid", _ => "Row" },
                "Playback" => $"Sensitivity {w.VisualizerSensitivity:0.#}",
                "Calendar" => w.CalendarStartOnMonday ? "Monday first" : "Sunday first",
                "Quotes" => d.RotationMinutes > 0 ? $"Every {d.RotationMinutes} min" : "Rotation off",
                "Content" => d.Title,
                "Note text" => w.NotesFontSize switch { 0 => "Small", 2 => "Large", 3 => "Extra large", _ => "Normal" },
                "Background" => !WidgetStyles.ShowPanel(w, _kind) ? "Off" :
                    (d.PanelColor.Length > 0 ? d.PanelColor : "Theme") + $" · {d.PanelOpacity:P0}",
                "Size and position" when _kind == K.Notes => $"{w.NotesWidth:0} × {w.NotesHeight:0}",
                "Size and position" when _kind == K.Media => $"{w.MediaWidth:0} × {w.MediaHeight:0}",
                "Size and position" => $"{w.BaseSizePercent(_kind) * d.Scale:0}%",
                "Effects" when _kind == K.Clock => $"Opacity {w.ClockOpacity:P0}",
                "Effects" when _kind == K.Day => $"Opacity {w.DayOpacity:P0}",
                "Effects" => $"Opacity {w.QuoteOpacity:P0}",
                "Appearance" => d.Ink.Length > 0 ? d.Ink : "",
                _ => ""
            };
        }
    }

    private string _styleName = "";

    // Explicit field groups keep resets local to one widget, including legacy
    // settings that several widget types share in the same profile object.
    internal void ResetSection(string title)
    {
        var w = Selected;
        var d = Design;
        var defaults = new WidgetSettings();
        var initial = new WidgetDesign();
        switch (title)
        {
            case "Clock style": d.Layout = initial.Layout; break;
            case "Style":
                if (_kind == K.Media) w.VisualizerStyle = defaults.VisualizerStyle;
                else d.StyleIndex = initial.StyleIndex;
                break;
            case "Typeface":
                d.Font = "";
                if (_kind == K.Clock) w.ClockFontMode = defaults.ClockFontMode;
                else if (_kind == K.Day) w.DayFontMode = defaults.DayFontMode;
                else w.QuoteFontMode = defaults.QuoteFontMode;
                break;
            case "Lettering":
                d.Weight = 0; d.Tracking = null; d.LineGap = 0; d.Vertical = false;
                if (_kind == K.Day) w.DaySpacingMode = defaults.DaySpacingMode;
                break;
            case "Text color":
                d.AutoContrast = false;
                d.Ink = d.Gradient = "";
                if (_kind == K.Clock) w.ClockColorMode = defaults.ClockColorMode;
                else if (_kind == K.Day) w.DayColorMode = defaults.DayColorMode;
                else w.QuoteColorMode = defaults.QuoteColorMode;
                break;
            case "Time and date":
                w.ClockTextAlignment = defaults.ClockTextAlignment;
                w.ClockIs24Hour = defaults.ClockIs24Hour;
                w.ClockShowDate = defaults.ClockShowDate;
                w.ClockShowSeconds = defaults.ClockShowSeconds;
                d.TimeZone = d.DateFormat = "";
                d.Separator = initial.Separator; d.PadHours = initial.PadHours;
                break;
            case "Minutes and date":
                d.MinuteFont = d.DateFont = "";
                d.MinuteOpacity = d.DateOpacity = 1;
                break;
            case "Weekday text":
                w.DayUseCustomText = false; w.DayCustomText = defaults.DayCustomText; w.DayCaseMode = defaults.DayCaseMode;
                break;
            case "Readings":
                w.SysMonOrientation = defaults.SysMonOrientation;
                w.SysMonShowCpu = defaults.SysMonShowCpu; w.SysMonShowRam = defaults.SysMonShowRam;
                w.SysMonShowGpu = defaults.SysMonShowGpu; w.SysMonShowDisk = defaults.SysMonShowDisk;
                w.SysMonShowLabels = defaults.SysMonShowLabels;
                break;
            case "Forecast":
                w.WeatherUseFahrenheit = defaults.WeatherUseFahrenheit;
                w.WeatherShowHiLo = defaults.WeatherShowHiLo;
                w.WeatherShowHumidity = defaults.WeatherShowHumidity;
                w.WeatherShowWind = defaults.WeatherShowWind;
                d.Compact = d.Forecast = false;
                break;
            case "Playback":
                w.MediaShowTrackDetails = defaults.MediaShowTrackDetails;
                w.VisualizerSensitivity = defaults.VisualizerSensitivity;
                break;
            case "Calendar": w.CalendarStartOnMonday = defaults.CalendarStartOnMonday; d.Items = ""; break;
            case "Quotes": d.CustomQuotes = ""; d.RotationMinutes = 0; break;
            case "Note text": w.NotesFontSize = defaults.NotesFontSize; break;
            case "Content":
                d.Title = d.Items = "";
                if (_kind == K.Countdown) d.Target = null;
                d.Minutes = initial.Minutes; d.PhotoSeconds = initial.PhotoSeconds;
                break;
            case "Effects":
                if (_kind == K.Clock)
                {
                    w.ClockGlow = defaults.ClockGlow; w.ClockOpacity = defaults.ClockOpacity;
                    d.Outline = d.Shadow = 0;
                }
                else if (_kind == K.Day) { w.DayGlow = defaults.DayGlow; w.DayOpacity = defaults.DayOpacity; }
                else w.QuoteOpacity = defaults.QuoteOpacity;
                break;
            case "Appearance":
                d.Ink = "";
                switch (_kind)
                {
                    case K.Weather: w.WeatherColorMode = defaults.WeatherColorMode; w.WeatherOpacity = defaults.WeatherOpacity; break;
                    case K.Calendar: w.CalendarColorMode = defaults.CalendarColorMode; w.CalendarOpacity = defaults.CalendarOpacity; break;
                    case K.Notes: w.NotesColorMode = defaults.NotesColorMode; w.NotesOpacity = defaults.NotesOpacity; break;
                    case K.Media:
                        w.VisualizerColorMode = defaults.VisualizerColorMode; w.VisualizerGlow = defaults.VisualizerGlow;
                        w.VisualizerOpacity = defaults.VisualizerOpacity; break;
                    case K.SystemMonitor:
                        w.SysMonColorMode = defaults.SysMonColorMode; w.SysMonGlow = defaults.SysMonGlow;
                        w.SysMonOpacity = defaults.SysMonOpacity; break;
                }
                break;
            case "Background":
                d.PanelColor = d.PanelEnd = "";
                d.Radius = initial.Radius; d.PanelOpacity = initial.PanelOpacity;
                d.PanelBorder = initial.PanelBorder; d.HidePanel = initial.HidePanel;
                switch (_kind)
                {
                    case K.Clock: w.ClockShowBackground = defaults.ClockShowBackground; break;
                    case K.Day: w.DayShowBackground = defaults.DayShowBackground; break;
                    case K.Quote: w.QuoteShowBackground = defaults.QuoteShowBackground; break;
                    case K.Weather: w.WeatherShowBackground = defaults.WeatherShowBackground; break;
                    case K.Notes: w.NotesShowBackground = defaults.NotesShowBackground; break;
                    case K.Calendar: w.CalendarShowBackground = defaults.CalendarShowBackground; break;
                    case K.Media: w.MediaShowBackground = defaults.MediaShowBackground; break;
                    case K.SystemMonitor: w.SysMonShowBackground = defaults.SysMonShowBackground; break;
                }
                break;
            case "Size and position":
                if (Root.WidgetsLocked || d.Locked) return;
                d.Scale = defaults.BaseSizePercent(_kind) / w.BaseSizePercent(_kind);
                d.Group = d.Monitor = "";
                if (_kind == K.Notes) { w.NotesWidth = defaults.NotesWidth; w.NotesHeight = defaults.NotesHeight; }
                if (_kind == K.Media) { w.MediaWidth = defaults.MediaWidth; w.MediaHeight = defaults.MediaHeight; }
                if (Frame is { } frame && _kind is K.Notes or K.Media)
                {
                    frame.Window.Width = _kind == K.Notes ? w.NotesWidth : w.MediaWidth;
                    frame.Window.Height = _kind == K.Notes ? w.NotesHeight : w.MediaHeight;
                }
                var (x, y) = defaults.Position(_kind);
                w.Move(_kind, x, y);
                if (Frame is { } target) { target.RestorePosition(); w.Move(_kind, target.Window.Left, target.Window.Top); }
                break;
        }
    }
}
