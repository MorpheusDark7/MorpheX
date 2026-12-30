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
    private const string More = "More options";

    // Each widget remembers its own state until the page closes.
    internal void ShowMore(bool open)
    {
        _expanded[(_kind, More)] = open;
        MoreOptions.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        MoreButton.Content = open ? "Fewer options" : More;
        MoreButton.Icon = new SymbolIcon(open ? SymbolRegular.ChevronUp24 : SymbolRegular.ChevronDown24);
        AutomationProperties.SetItemStatus(MoreButton, open ? "Expanded" : "Collapsed");
    }

    private void More_Click(object sender, RoutedEventArgs e)
    {
        bool open = !MoreOptions.IsVisible;
        double offset = Scroll.VerticalOffset;
        ShowMore(open);
        if (!open) return;
        // After the End key, WPF would otherwise follow the new end of the page.
        Scroll.ScrollToVerticalOffset(offset);
        // Bring the new sections on screen without hiding the button below the preview.
        UpdateLayout();
        var origin = new System.Windows.Point();
        double below = MoreOptions.TranslatePoint(origin, Scroll).Y + MoreOptions.ActualHeight + 8 - Scroll.ViewportHeight;
        double above = MoreRow.TranslatePoint(origin, Scroll).Y - Pinned.ActualHeight - 8;
        if (Math.Min(below, above) is > 0 and var distance) Scroll.ScrollToVerticalOffset(Scroll.VerticalOffset + distance);
    }

    private void ResetBasics_Click(object sender, RoutedEventArgs e)
    {
        string size = Root.WidgetsLocked || Design.Locked || _kind is K.Media or K.Notes ? "style, color" : "style, color, size";
        if (!ModernDialogWindow.Confirm("Widget settings", "Reset basic options?",
            $"Restore the default {size} and switches for the selected widget. Your text, lists, dates and files will be kept.",
            "Reset", "Cancel", owner: Window.GetWindow(this))) return;
        ResetSection("Basics");
        OpenEditor(_kind, _copy);
        Changed();
        ResetBasics.Focus();
    }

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
            // Weather needs a place before anything else is useful.
            IsChecked = _expanded.GetValueOrDefault(key, title == "Location" && Selected is
                { WeatherLocationName.Length: 0, WeatherLat: 0, WeatherLon: 0 }),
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
                "Location" => w.WeatherLocationName,
                "Time and date" => d.TimeZone.Length > 0 ? d.TimeZone : "Local time",
                "Forecast" => d.Compact ? "Compact" : "Detailed",
                "Layout" => w.SysMonOrientation switch { 1 => "Column", 2 => "Grid", _ => "Row" },
                "Visualizer" => $"Sensitivity {w.VisualizerSensitivity:0.#}",
                "Rotation" => d.RotationMinutes > 0 ? $"Every {d.RotationMinutes} min" : "Off",
                "Text" when _kind >= K.Focus => d.Title,
                "Text" => d.Weight == 0 ? "Default weight" : $"Weight {d.Weight}",
                "Colors" => d.AutoContrast ? "Match wallpaper" : d.Ink,
                "Background" => !WidgetStyles.ShowPanel(w, _kind) ? "Off" :
                    (d.PanelColor.Length > 0 ? d.PanelColor : "Theme") + $" · {d.PanelOpacity:P0}",
                "Size and position" when _kind == K.Notes => $"{w.NotesWidth:0} × {w.NotesHeight:0}",
                "Size and position" => $"{w.MediaWidth:0} × {w.MediaHeight:0}",
                "Position" => $"{w.Position(_kind).X:0}, {w.Position(_kind).Y:0}",
                _ => ""
            };
        }
    }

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
            case "Basics": ResetBasicOptions(w, d, defaults, initial); break;
            case "Text":
                d.Weight = 0; d.Tracking = null; d.LineGap = 0; d.Vertical = false;
                d.MinuteFont = d.DateFont = d.Title = "";
                d.MinuteOpacity = d.DateOpacity = 1;
                if (_kind == K.Day) { w.DaySpacingMode = defaults.DaySpacingMode; w.DayCaseMode = defaults.DayCaseMode; }
                break;
            case "Time and date":
                w.ClockTextAlignment = defaults.ClockTextAlignment;
                d.TimeZone = d.DateFormat = "";
                d.Separator = initial.Separator; d.PadHours = initial.PadHours;
                break;
            case "Layout":
                w.SysMonOrientation = defaults.SysMonOrientation;
                w.SysMonShowLabels = defaults.SysMonShowLabels;
                break;
            case "Forecast":
                w.WeatherShowHiLo = defaults.WeatherShowHiLo;
                w.WeatherShowHumidity = defaults.WeatherShowHumidity;
                w.WeatherShowWind = defaults.WeatherShowWind;
                d.Compact = false;
                break;
            case "Visualizer": w.VisualizerSensitivity = defaults.VisualizerSensitivity; break;
            case "Events": d.Items = ""; break;
            case "Rotation": d.RotationMinutes = 0; break;
            case "Colors":
                d.AutoContrast = false;
                d.Ink = d.Gradient = "";
                switch (_kind)
                {
                    case K.Clock:
                        w.ClockGlow = defaults.ClockGlow; w.ClockOpacity = defaults.ClockOpacity;
                        d.Outline = d.Shadow = 0; break;
                    case K.Day: w.DayGlow = defaults.DayGlow; w.DayOpacity = defaults.DayOpacity; break;
                    case K.Quote: w.QuoteOpacity = defaults.QuoteOpacity; break;
                    case K.Weather: w.WeatherOpacity = defaults.WeatherOpacity; break;
                    case K.Calendar: w.CalendarOpacity = defaults.CalendarOpacity; break;
                    case K.Notes: w.NotesOpacity = defaults.NotesOpacity; break;
                    case K.Media: w.VisualizerGlow = defaults.VisualizerGlow; w.VisualizerOpacity = defaults.VisualizerOpacity; break;
                    case K.SystemMonitor: w.SysMonGlow = defaults.SysMonGlow; w.SysMonOpacity = defaults.SysMonOpacity; break;
                }
                break;
            case "Background":
                d.PanelColor = d.PanelEnd = "";
                d.Radius = initial.Radius; d.PanelOpacity = initial.PanelOpacity;
                d.PanelBorder = initial.PanelBorder;
                break;
            case "Position":
            case "Size and position":
                if (Root.WidgetsLocked || d.Locked) return;
                if (_kind is K.Media or K.Notes) d.Scale = defaults.BaseSizePercent(_kind) / w.BaseSizePercent(_kind);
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

    // Leaves typed content alone: it can be cleared in its own field.
    private void ResetBasicOptions(WidgetSettings w, WidgetDesign d, WidgetSettings defaults, WidgetDesign initial)
    {
        d.StyleIndex = initial.StyleIndex;
        d.AutoContrast = false;
        d.Ink = "";
        d.HidePanel = initial.HidePanel;
        if (!Root.WidgetsLocked && !d.Locked && _kind is not (K.Media or K.Notes))
            d.Scale = defaults.BaseSizePercent(_kind) / w.BaseSizePercent(_kind);
        switch (_kind)
        {
            case K.Clock:
                // Match choosing the default style, which also restores its date format.
                Preset(w, initial.Layout);
                d.Weight = initial.Weight; d.DateFormat = initial.DateFormat;
                w.ClockFontMode = defaults.ClockFontMode; w.ClockTextAlignment = defaults.ClockTextAlignment;
                w.ClockColorMode = defaults.ClockColorMode; w.ClockShowBackground = defaults.ClockShowBackground;
                w.ClockIs24Hour = defaults.ClockIs24Hour; w.ClockShowDate = defaults.ClockShowDate;
                w.ClockShowSeconds = defaults.ClockShowSeconds;
                break;
            case K.Day:
                d.Font = ""; w.DayFontMode = defaults.DayFontMode; w.DayUseCustomText = false;
                w.DayColorMode = defaults.DayColorMode; w.DayShowBackground = defaults.DayShowBackground;
                break;
            case K.Quote:
                d.Font = ""; w.QuoteFontMode = defaults.QuoteFontMode;
                w.QuoteColorMode = defaults.QuoteColorMode; w.QuoteShowBackground = defaults.QuoteShowBackground;
                break;
            case K.Media:
                w.VisualizerStyle = defaults.VisualizerStyle; w.MediaShowTrackDetails = defaults.MediaShowTrackDetails;
                w.VisualizerColorMode = defaults.VisualizerColorMode; w.MediaShowBackground = defaults.MediaShowBackground;
                break;
            case K.Calendar:
                w.CalendarStartOnMonday = defaults.CalendarStartOnMonday;
                w.CalendarColorMode = defaults.CalendarColorMode; w.CalendarShowBackground = defaults.CalendarShowBackground;
                break;
            case K.Notes:
                w.NotesFontSize = defaults.NotesFontSize;
                w.NotesColorMode = defaults.NotesColorMode; w.NotesShowBackground = defaults.NotesShowBackground;
                break;
            case K.Weather:
                w.WeatherUseFahrenheit = defaults.WeatherUseFahrenheit; d.Forecast = false;
                w.WeatherColorMode = defaults.WeatherColorMode; w.WeatherShowBackground = defaults.WeatherShowBackground;
                break;
            case K.SystemMonitor:
                w.SysMonShowCpu = defaults.SysMonShowCpu; w.SysMonShowRam = defaults.SysMonShowRam;
                w.SysMonShowGpu = defaults.SysMonShowGpu; w.SysMonShowDisk = defaults.SysMonShowDisk;
                w.SysMonColorMode = defaults.SysMonColorMode; w.SysMonShowBackground = defaults.SysMonShowBackground;
                break;
            case K.Focus: d.Minutes = initial.Minutes; break;
            case K.Photos: d.PhotoSeconds = initial.PhotoSeconds; break;
        }
    }
}
