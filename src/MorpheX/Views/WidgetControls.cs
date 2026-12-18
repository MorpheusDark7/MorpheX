using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using MorpheX.Core.Configuration;
using MorpheX.Services;
using MorpheX.Widgets;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using Panel = System.Windows.Controls.Panel;
using Screen = System.Windows.Forms.Screen;
using TextBox = System.Windows.Controls.TextBox;
using K = MorpheX.Core.Configuration.WidgetKind;

namespace MorpheX;

public partial class WidgetsPage
{
    private void Changed()
    {
        if (_building) return;
        RefreshSelection();
        QueueSave();
    }

    private static void Heading(Panel panel, string text)
    {
        var heading = new System.Windows.Controls.Label { Content = text };
        heading.SetResourceReference(StyleProperty, "EditorHeading");
        panel.Children.Add(heading);
    }

    private static void Field(Panel panel, string label, FrameworkElement element)
    {
        var row = new DockPanel { Margin = new Thickness(0, 6, 0, 6), MinHeight = 32 };
        var text = new TextBlock { Text = label, Width = 168, Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        text.SetResourceReference(StyleProperty, "SettingLabelStyle");
        if (element is TextBlock value)
            value.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        row.Children.Add(text);
        row.Children.Add(element);
        System.Windows.Automation.AutomationProperties.SetName(element, label);
        panel.Children.Add(row);
    }

    private Wpf.Ui.Controls.ToggleSwitch? _lockToggle;

    private Wpf.Ui.Controls.ToggleSwitch Toggle(Panel panel, string label, bool value, Action<bool> apply)
    {
        var toggle = new Wpf.Ui.Controls.ToggleSwitch { IsChecked = value };
        toggle.Click += (_, _) => { apply(toggle.IsChecked == true); Changed(); };
        Field(panel, label, toggle);
        return toggle;
    }

    private TextBox Input(Panel panel, string label, string value, Action<string> apply, bool multi = false, int limit = 60)
    {
        var input = new TextBox
        {
            Text = value,
            AcceptsReturn = multi,
            Height = multi ? 110 : 34,
            VerticalScrollBarVisibility = multi ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
            TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MaxLength = multi ? 4096 : limit
        };
        input.TextChanged += (_, _) => { apply(input.Text); Changed(); };
        Field(panel, label, input);
        return input;
    }

    private Slider Range(Panel panel, string label, double value, double min, double max, double step, Action<double> apply)
    {
        var box = new DockPanel();
        var number = new TextBlock { Width = 62, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Text = value.ToString("0.##") };
        number.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorPrimaryBrush");
        DockPanel.SetDock(number, Dock.Right);
        box.Children.Add(number);
        var slider = new Slider
        {
            Minimum = min,
            Maximum = max,
            TickFrequency = step,
            Value = value,
            SmallChange = step,
            IsSnapToTickEnabled = true,
            MinHeight = 34
        };
        System.Windows.Automation.AutomationProperties.SetName(slider, label);
        slider.ValueChanged += (_, e) =>
        {
            double next = Math.Round(e.NewValue, 2);
            number.Text = next.ToString("0.##");
            if (_building) return;
            apply(next);
            Changed();
        };
        box.Children.Add(slider);
        Field(panel, label, box);
        return slider;
    }

    private void Choose(Panel panel, string label, IEnumerable<(string Key, string Name)> items, string key, Action<string> apply)
    {
        var list = items.Select(i => new { i.Key, i.Name }).ToList();
        var input = new ComboBox { ItemsSource = list, DisplayMemberPath = "Name", SelectedValuePath = "Key", SelectedValue = key };
        input.SelectionChanged += (_, _) =>
        {
            if (input.SelectedValue is string value) { apply(value); Changed(); }
        };
        Field(panel, label, input);
    }

    private void ApplyLook(string name)
    {
        var d = Design;
        d.Weight = name == "Minimal" ? 300 : 400;
        d.AutoContrast = false;
        d.Gradient = name == "Neon" ? "#AF89FF" : "";
        d.Ink = name switch { "Neon" => "#64F6FF", "Editorial" => "#FFF2D8", _ => "" };
        d.Shadow = name == "Midnight" ? 12 : 0;
        d.PanelOpacity = name == "Frost" ? .65 : 1;
        d.Font = "";
        int font = name switch
        {
            "Minimal" => 27,
            "Frost" => 13,
            "Midnight" => 22,
            "Editorial" => 11,
            "Neon" => 10,
            "Retro" => 30,
            _ => 9
        };
        bool panel = name is "Frost" or "Midnight";
        if (_kind == K.Clock)
        {
            Selected.ClockFontMode = font;
            Selected.ClockShowBackground = panel;
            Selected.ClockGlow = name == "Neon";
        }
        if (_kind == K.Day)
        {
            Selected.DayFontMode = font;
            Selected.DayShowBackground = panel;
            Selected.DayGlow = name == "Neon";
        }
        if (_kind == K.Quote)
        {
            Selected.QuoteFontMode = font;
            Selected.QuoteShowBackground = panel;
        }
    }

    private void BuildControls()
    {
        var d = Design;
        var w = Selected;
        if (_kind >= K.Focus)
        {
            Heading(ToolOptions, "Content");
            Input(ToolOptions, "Title", d.Title, v => d.Title = v);
        }
        switch (_kind)
        {
            case K.Day:
                Heading(ToolOptions, "Weekday text");
                var custom = Toggle(ToolOptions, "Use custom text", w.DayUseCustomText, v => w.DayUseCustomText = v);
                var text = Input(ToolOptions, "Text (20 characters)", w.DayCustomText ?? "", v => w.DayCustomText = v, limit: 20);
                text.IsEnabled = w.DayUseCustomText;
                custom.Click += (_, _) => text.IsEnabled = w.DayUseCustomText;
                Options(ToolOptions, "Weekday case", w.DayCaseMode, v => w.DayCaseMode = v, "UPPERCASE", "Title Case", "lowercase");
                break;
            case K.SystemMonitor:
                Heading(ToolOptions, "Readings");
                Options(ToolOptions, "Layout", w.SysMonOrientation, v => w.SysMonOrientation = v, "Row", "Column", "Grid");
                Toggle(ToolOptions, "Processor", w.SysMonShowCpu, v => w.SysMonShowCpu = v);
                Toggle(ToolOptions, "Memory", w.SysMonShowRam, v => w.SysMonShowRam = v);
                Toggle(ToolOptions, "Graphics", w.SysMonShowGpu, v => w.SysMonShowGpu = v);
                Toggle(ToolOptions, "Disk", w.SysMonShowDisk, v => w.SysMonShowDisk = v);
                Toggle(ToolOptions, "Show labels", w.SysMonShowLabels, v => w.SysMonShowLabels = v);
                break;
            case K.Media:
                Heading(ToolOptions, "Playback");
                Toggle(ToolOptions, "Track details", w.MediaShowTrackDetails, v => w.MediaShowTrackDetails = v);
                Options(ToolOptions, "Visualizer", w.VisualizerStyle, v => w.VisualizerStyle = v, "Equalizer bars", "Mirrored bars", "Waveform");
                Range(ToolOptions, "Sensitivity", w.VisualizerSensitivity, .2, 3, .1, v => w.VisualizerSensitivity = v);
                break;
            case K.Notes:
                Heading(ToolOptions, "Note text");
                Options(ToolOptions, "Text size", w.NotesFontSize, v => w.NotesFontSize = v, "Small", "Normal", "Large", "Extra large");
                break;
            case K.Focus:
                Range(ToolOptions, "Focus minutes", d.Minutes, 1, 120, 1, v => d.Minutes = (int)v);
                break;
            case K.Tasks:
                Input(ToolOptions, "One task per line", d.Items, v => d.Items = v, true);
                break;
            case K.Countdown:
                var picker = new DatePicker { SelectedDate = d.Target?.LocalDateTime.Date };
                var time = new TextBox { Text = d.Target?.LocalDateTime.ToString("HH:mm") ?? "00:00" };
                void UpdateTarget()
                {
                    if (!TimeOnly.TryParse(time.Text, out var t)) { time.ToolTip = "Use HH:mm"; return; }
                    d.Target = picker.SelectedDate is DateTime day ? new DateTimeOffset(day.Date.Add(t.ToTimeSpan())) : null;
                    Changed();
                }
                picker.SelectedDateChanged += (_, _) => UpdateTarget();
                time.TextChanged += (_, _) => UpdateTarget();
                Field(ToolOptions, "Date", picker);
                Field(ToolOptions, "Local time (HH:mm)", time);
                break;
            case K.Photos:
            case K.Launcher:
                bool apps = _kind == K.Launcher;
                var choose = new Button { Content = apps ? "Select programs…" : "Select images…" };
                choose.Click += (_, _) =>
                {
                    var dialog = new Microsoft.Win32.OpenFileDialog
                    {
                        Multiselect = true,
                        Filter = apps ? "Applications|*.exe" : "Pictures|*.png;*.jpg;*.jpeg;*.bmp"
                    };
                    if (dialog.ShowDialog() != true) return;
                    d.Items = string.Join("\n", dialog.FileNames);
                    OpenEditor(_kind, _copy);
                    Changed();
                };
                Field(ToolOptions, "Local files", choose);
                var files = d.Items.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (files.Length > 0)
                {
                    Field(ToolOptions, "Selection", new TextBlock { Text = string.Join(", ", files.Select(Path.GetFileName)), TextWrapping = TextWrapping.Wrap });
                    var clear = new Button { Content = "Clear selection" };
                    clear.Click += (_, _) => { d.Items = ""; OpenEditor(_kind, _copy); Changed(); };
                    Field(ToolOptions, "", clear);
                }
                if (!apps) Range(ToolOptions, "Seconds per photo", d.PhotoSeconds, 10, 600, 10, v => d.PhotoSeconds = (int)v);
                break;
            case K.Calendar:
                Heading(ToolOptions, "Calendar");
                Toggle(ToolOptions, "Start on Monday", w.CalendarStartOnMonday, v => w.CalendarStartOnMonday = v);
                Input(ToolOptions, "YYYY-MM-DD and title, one per line", d.Items, v => d.Items = v, true);
                break;
            case K.Quote:
                Heading(ToolOptions, "Quotes");
                Input(ToolOptions, "One quote per line", d.CustomQuotes, v => d.CustomQuotes = v, true);
                Range(ToolOptions, "Rotate every (min) · 0 off", d.RotationMinutes, 0, 120, 1, v => d.RotationMinutes = (int)v);
                break;
            case K.Weather:
                Heading(ToolOptions, "Forecast");
                Options(ToolOptions, "Temperature", w.WeatherUseFahrenheit ? 1 : 0, v => w.WeatherUseFahrenheit = v == 1, "Celsius (°C)", "Fahrenheit (°F)");
                var compact = Toggle(ToolOptions, "Compact view", d.Compact, v => d.Compact = v);
                var details = new StackPanel { IsEnabled = !d.Compact };
                ToolOptions.Children.Add(details);
                compact.Click += (_, _) => details.IsEnabled = !d.Compact;
                Toggle(details, "High and low", w.WeatherShowHiLo, v => w.WeatherShowHiLo = v);
                Toggle(details, "Humidity", w.WeatherShowHumidity, v => w.WeatherShowHumidity = v);
                Toggle(details, "Wind speed", w.WeatherShowWind, v => w.WeatherShowWind = v);
                Toggle(details, "Five-day outlook", d.Forecast, v => d.Forecast = v);
                break;
        }
        if (_kind is K.Clock or K.Day or K.Quote)
        {
            Heading(Advanced, "Lettering");
            var styles = new[] { "Minimal", "Frost", "Midnight", "Editorial", "Neon", "Retro", "Monochrome" };
            Choose(Advanced, "Apply preset", styles.Select(name => (name, name)).Prepend(("", "Choose a preset")), "", name =>
            {
                if (name.Length == 0) return;
                ApplyLook(name);
                Dispatcher.InvokeAsync(() => { if (Editor.IsVisible) OpenEditor(_kind, _copy); });
            });
            Range(Advanced, "Weight", d.Weight == 0 ? _kind == K.Clock ? 300 : 400 : d.Weight, 100, 900, 100, v => d.Weight = (int)v);
            if (_kind != K.Quote)
            {
                Range(Advanced, "Letter spacing (%)", (_kind == K.Day ? DayWidget.LetterSpacing(w) : d.Tracking ?? 0) * 100, 0, 80, 1, v => d.Tracking = v / 100);
                Range(Advanced, "Line spacing", d.LineGap, -10, 35, 1, v => d.LineGap = v);
                Toggle(Advanced, "Vertical", d.Vertical, v => d.Vertical = v);
            }
            Heading(Advanced, "Text color");
            AddPalette(w);
            Toggle(Advanced, "Match wallpaper contrast", d.AutoContrast, v => d.AutoContrast = v);
            Input(Advanced, "Custom color (#RRGGBB)", d.Ink, v => d.Ink = v.Trim());
            Input(Advanced, "Gradient end", d.Gradient, v => d.Gradient = v.Trim());
        }
        if (_kind == K.Clock)
        {
            var faces = _fonts.Select(f => (f.Key, f.Name));
            Heading(Advanced, "Minutes and date");
            Choose(Advanced, "Minutes", faces.Prepend(("", "Match hours")), d.MinuteFont, v => d.MinuteFont = v);
            Choose(Advanced, "Date", faces.Prepend(("", "Segoe UI")), d.DateFont, v => d.DateFont = v);
            Range(Advanced, "Minute opacity (%)", 100 * d.MinuteOpacity, 5, 100, 1, v => d.MinuteOpacity = v / 100);
            Range(Advanced, "Date opacity (%)", 100 * d.DateOpacity, 5, 100, 1, v => d.DateOpacity = v / 100);
            Heading(Advanced, "Time and date");
            Options(Advanced, "Alignment", w.ClockTextAlignment, v => w.ClockTextAlignment = v, "Left", "Center", "Right");
            Toggle(Advanced, "24-hour time", w.ClockIs24Hour, v => w.ClockIs24Hour = v);
            Toggle(Advanced, "Show seconds", w.ClockShowSeconds, v => w.ClockShowSeconds = v);
            Toggle(Advanced, "Show date", w.ClockShowDate, v => w.ClockShowDate = v);
            Choose(Advanced, "Time zone", TimeZoneInfo.GetSystemTimeZones().Select(z => (z.Id, z.DisplayName)).Prepend(("", "Local time")), d.TimeZone, v => d.TimeZone = v);
            Input(Advanced, "Separator", d.Separator, v => d.Separator = v, limit: 4);
            Input(Advanced, "Date format", d.DateFormat, v => d.DateFormat = v);
            Toggle(Advanced, "Leading zero", d.PadHours, v => d.PadHours = v);
        }
        AddAppearance(w, d);
        AddPlacement(w, d);
    }

    private Action? _syncDimensions;

    private void AddPlacement(WidgetSettings w, WidgetDesign d)
    {
        Heading(Placement, "Size and position");
        if (_kind is K.Media or K.Notes)
        {
            bool notes = _kind == K.Notes;
            var width = Range(Placement, "Width", notes ? w.NotesWidth : w.MediaWidth, notes ? 140 : 240, 4096, 1, v =>
            {
                if (notes) Selected.NotesWidth = v; else Selected.MediaWidth = v;
                if (Frame != null) Frame.Window.Width = v;
            });
            var height = Range(Placement, "Height", notes ? w.NotesHeight : w.MediaHeight, notes ? 100 : 110, 2160, 1, v =>
            {
                if (notes) Selected.NotesHeight = v; else Selected.MediaHeight = v;
                if (Frame != null) Frame.Window.Height = v;
            });
            _syncDimensions = () =>
            {
                width.Value = notes ? w.NotesWidth : w.MediaWidth;
                height.Value = notes ? w.NotesHeight : w.MediaHeight;
            };
        }
        else
        {
            // Display a single percentage, including the base size used by older profiles.
            double basis = w.BaseSizePercent(_kind);
            var size = Range(Placement, "Widget size (%)", Math.Round(d.Scale * basis),
                Math.Ceiling(.35 * basis), Math.Floor(3 * basis), 1, v => d.Scale = v / basis);
            _syncDimensions = () => size.Value = Math.Round(d.Scale * basis);
        }
        var displays = Screen.AllScreens;
        var current = displays.Any(s => s.DeviceName == d.Monitor) ? d.Monitor : "";
        Choose(Placement, "Move to display", displays.Select((s, i) =>
            (s.DeviceName, $"Display {i + 1}   ·   {s.Bounds.Width} × {s.Bounds.Height}"))
            .Prepend(("", "Current position")), current, v =>
            {
                if (v.Length == 0) { d.Monitor = ""; return; }
                if (Screen.AllScreens.FirstOrDefault(s => s.DeviceName == v) is not { } screen) return;
                d.Monitor = v;
                if (Frame == null) { Selected.Enable(_kind, true); Host.WidgetService.ApplySettings(); PopulateControlsFromSettings(Selected); }
                Frame?.CenterOn(screen);
            });
        Input(Placement, "Move together by group", d.Group, v => d.Group = v.Trim());
        _lockToggle = Toggle(Placement, "Lock position", Root.WidgetsLocked || d.Locked,
            v => Host.WidgetService.SetLocked(_kind, Selected, v));
        Toggle(Placement, "Click through", d.PassThrough, v => d.PassThrough = v);
    }
}
