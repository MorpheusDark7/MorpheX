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

    private static DockPanel Field(Panel panel, string label, FrameworkElement element)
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
        return row;
    }

    private Wpf.Ui.Controls.ToggleSwitch Toggle(Panel panel, string label, bool value, Action<bool> apply)
    {
        var toggle = new Wpf.Ui.Controls.ToggleSwitch { IsChecked = value, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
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

    // Show the everyday choices first. Everything else sits in named groups under More options.
    private void BuildControls()
    {
        var d = Design;
        var w = Selected;
        _syncDimensions = _syncPalette = _syncBackground = null;
        _sizeRow = null;
        AddWidgetStyles(d, w);
        AddContent(w, d);
        if (_kind < K.Focus) AddPalette(Basics, w, d);
        if (_kind is not (K.Media or K.Notes))
        {
            // Display a single percentage, including the base size used by older profiles.
            double basis = w.BaseSizePercent(_kind);
            var size = Range(Basics, "Widget size (%)", Math.Round(d.Scale * basis),
                Math.Ceiling(.35 * basis), Math.Floor(3 * basis), 1, v => d.Scale = v / basis);
            _sizeRow = (FrameworkElement)Basics.Children[^1];
            _syncDimensions = () => size.Value = Math.Round(d.Scale * basis);
        }
        Toggle(Basics, "Show background", WidgetStyles.ShowPanel(w, _kind), v =>
        {
            SetBackground(w, d, v);
            _syncBackground?.Invoke();
        });
        AddText(w, d);
        AddColors(w, d);
        AddBackground(w, d);
        AddPlacement(w, d);
    }

    private void AddContent(WidgetSettings w, WidgetDesign d)
    {
        StackPanel fields = Basics;
        switch (_kind)
        {
            case K.Clock:
                Toggle(fields, "24-hour time", w.ClockIs24Hour, v => w.ClockIs24Hour = v);
                Toggle(fields, "Show seconds", w.ClockShowSeconds, v => w.ClockShowSeconds = v);
                Toggle(fields, "Show date", w.ClockShowDate, v => w.ClockShowDate = v);
                fields = Section(Advanced, "Time and date");
                Choose(fields, "Time zone", TimeZoneInfo.GetSystemTimeZones().Select(z => (z.Id, z.DisplayName)).Prepend(("", "Local time")), d.TimeZone, v => d.TimeZone = v);
                Input(fields, "Date format", d.DateFormat, v => d.DateFormat = v);
                Input(fields, "Separator", d.Separator, v => d.Separator = v, limit: 4);
                Toggle(fields, "Leading zero", d.PadHours, v => d.PadHours = v);
                Options(fields, "Alignment", w.ClockTextAlignment, v => w.ClockTextAlignment = v, "Left", "Center", "Right");
                break;
            case K.Day:
                var custom = Toggle(fields, "Use custom text", w.DayUseCustomText, v => w.DayUseCustomText = v);
                Input(fields, "Text (20 characters)", w.DayCustomText ?? "", v => w.DayCustomText = v, limit: 20);
                var row = (FrameworkElement)fields.Children[^1];
                void ShowText() => row.Visibility = w.DayUseCustomText ? Visibility.Visible : Visibility.Collapsed;
                ShowText();
                custom.Click += (_, _) => ShowText();
                break;
            case K.SystemMonitor:
                Toggle(fields, "Processor", w.SysMonShowCpu, v => w.SysMonShowCpu = v);
                Toggle(fields, "Memory", w.SysMonShowRam, v => w.SysMonShowRam = v);
                Toggle(fields, "Graphics", w.SysMonShowGpu, v => w.SysMonShowGpu = v);
                Toggle(fields, "Disk", w.SysMonShowDisk, v => w.SysMonShowDisk = v);
                fields = Section(Advanced, "Layout");
                Options(fields, "Arrange readings", w.SysMonOrientation, v => w.SysMonOrientation = v, "Row", "Column", "Grid");
                Toggle(fields, "Show labels", w.SysMonShowLabels, v => w.SysMonShowLabels = v);
                break;
            case K.Media:
                Toggle(fields, "Track details", w.MediaShowTrackDetails, v => w.MediaShowTrackDetails = v);
                fields = Section(Advanced, "Visualizer");
                Range(fields, "Sensitivity", w.VisualizerSensitivity, .2, 3, .1, v => w.VisualizerSensitivity = v);
                break;
            case K.Notes:
                Options(fields, "Text size", w.NotesFontSize, v => w.NotesFontSize = v, "Small", "Normal", "Large", "Extra large");
                break;
            case K.Focus:
                Range(fields, "Focus minutes", d.Minutes, 1, 120, 1, v => d.Minutes = (int)v);
                break;
            case K.Tasks:
                Input(fields, "One task per line", d.Items, v => d.Items = v, true);
                break;
            case K.Countdown:
                Input(fields, "Title", d.Title, v => d.Title = v);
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
                Field(fields, "Date", picker);
                Field(fields, "Local time (HH:mm)", time);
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
                Field(fields, "Local files", choose);
                var files = d.Items.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                if (files.Length > 0)
                {
                    Field(fields, "Selection", new TextBlock { Text = string.Join(", ", files.Select(Path.GetFileName)), TextWrapping = TextWrapping.Wrap });
                    var clear = new Button { Content = "Clear selection" };
                    clear.Click += (_, _) => { d.Items = ""; OpenEditor(_kind, _copy); Changed(); };
                    Field(fields, "", clear);
                }
                if (!apps) Range(fields, "Seconds per photo", d.PhotoSeconds, 10, 600, 10, v => d.PhotoSeconds = (int)v);
                break;
            case K.Calendar:
                Toggle(fields, "Start on Monday", w.CalendarStartOnMonday, v => w.CalendarStartOnMonday = v);
                fields = Section(Advanced, "Events");
                Input(fields, "YYYY-MM-DD and title, one per line", d.Items, v => d.Items = v, true);
                break;
            case K.Quote:
                Input(fields, "Your quotes, one per line", d.CustomQuotes, v => d.CustomQuotes = v, true);
                fields = Section(Advanced, "Rotation");
                Range(fields, "Rotate every (min) · 0 off", d.RotationMinutes, 0, 120, 1, v => d.RotationMinutes = (int)v);
                break;
            case K.Weather:
                Options(fields, "Temperature", w.WeatherUseFahrenheit ? 1 : 0, v => w.WeatherUseFahrenheit = v == 1, "Celsius (°C)", "Fahrenheit (°F)");
                var outlook = Toggle(fields, "Five-day outlook", d.Forecast, v => d.Forecast = v);
                fields = Section(Advanced, "Forecast");
                var compact = Toggle(fields, "Compact view", d.Compact, v => d.Compact = v);
                var details = new StackPanel();
                fields.Children.Add(details);
                Toggle(details, "High and low", w.WeatherShowHiLo, v => w.WeatherShowHiLo = v);
                Toggle(details, "Humidity", w.WeatherShowHumidity, v => w.WeatherShowHumidity = v);
                Toggle(details, "Wind speed", w.WeatherShowWind, v => w.WeatherShowWind = v);
                void SyncCompact()
                {
                    details.IsEnabled = outlook.IsEnabled = !d.Compact;
                    outlook.ToolTip = d.Compact ? "Turn off Compact view under Forecast to show the outlook." : null;
                }
                ToolTipService.SetShowOnDisabled(outlook, true);
                SyncCompact();
                compact.Click += (_, _) => SyncCompact();
                break;
        }
    }

    private void AddText(WidgetSettings w, WidgetDesign d)
    {
        if (_kind >= K.Focus && _kind != K.Countdown)
            Input(Section(Advanced, "Text"), "Title", d.Title, v => d.Title = v);
        if (_kind is not (K.Clock or K.Day or K.Quote)) return;
        var fields = Section(Advanced, "Text");
        var styles = new[] { "Minimal", "Frost", "Midnight", "Editorial", "Neon", "Retro", "Monochrome" };
        Choose(fields, "Apply preset", styles.Select(name => (name, name)).Prepend(("", "Choose a preset")), "", name =>
        {
            if (name.Length == 0) return;
            ApplyLook(name);
            Dispatcher.InvokeAsync(() => { if (Editor.IsVisible) OpenEditor(_kind, _copy); });
        });
        if (_kind == K.Day)
            Options(fields, "Weekday case", w.DayCaseMode, v => w.DayCaseMode = v, "UPPERCASE", "Title Case", "lowercase");
        Range(fields, "Weight", d.Weight == 0 ? _kind == K.Clock ? 300 : 400 : d.Weight, 100, 900, 100, v => d.Weight = (int)v);
        if (_kind == K.Quote) return;
        Range(fields, "Letter spacing (%)", (_kind == K.Day ? DayWidget.LetterSpacing(w) : d.Tracking ?? 0) * 100, 0, 80, 1, v => d.Tracking = v / 100);
        Range(fields, "Line spacing", d.LineGap, -10, 35, 1, v => d.LineGap = v);
        Toggle(fields, "Vertical", d.Vertical, v => d.Vertical = v);
        if (_kind != K.Clock) return;
        var faces = _fonts.Select(f => (f.Key, f.Name));
        Choose(fields, "Minutes font", faces.Prepend(("", "Match hours")), d.MinuteFont, v => d.MinuteFont = v);
        Choose(fields, "Date font", faces.Prepend(("", "Segoe UI")), d.DateFont, v => d.DateFont = v);
        Range(fields, "Minute opacity (%)", 100 * d.MinuteOpacity, 5, 100, 1, v => d.MinuteOpacity = v / 100);
        Range(fields, "Date opacity (%)", 100 * d.DateOpacity, 5, 100, 1, v => d.DateOpacity = v / 100);
    }

    private Action? _syncDimensions;
    private FrameworkElement? _sizeRow;

    private void AddPlacement(WidgetSettings w, WidgetDesign d)
    {
        PlacementHeader.Content = SectionHeader(_kind is K.Media or K.Notes ? "Size and position" : "Position", Placement);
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
        AddCoordinates(w);
        var displays = Screen.AllScreens;
        var current = displays.Any(s => s.DeviceName == d.Monitor) ? d.Monitor : "";
        Choose(Placement, "Move to display", displays.Select((s, i) =>
            (s.DeviceName, $"Display {i + 1}   ·   {s.Bounds.Width} × {s.Bounds.Height}"))
            .Prepend(("", "Current position")), current, v =>
            {
                if (v.Length == 0) { d.Monitor = ""; return; }
                if (Screen.AllScreens.FirstOrDefault(s => s.DeviceName == v) is not { } screen) return;
                d.Monitor = v;
                if (Frame != null) CenterWidget(screen);
                else
                {
                    // Use the unscaled preview size before the Viewbox fits it into the editor.
                    var dpi = VisualTreeHelper.GetDpi(this);
                    var area = screen.WorkingArea;
                    w.Move(_kind, area.X / dpi.DpiScaleX + Math.Max(0, area.Width / dpi.DpiScaleX - Preview.DesiredSize.Width) / 2,
                        area.Y / dpi.DpiScaleY + Math.Max(0, area.Height / dpi.DpiScaleY - Preview.DesiredSize.Height) / 2);
                }
            });
        Input(Placement, "Move together by group", d.Group, v => d.Group = v.Trim());
    }

    private void AddCoordinates(WidgetSettings w)
    {
        var kind = _kind;
        var row = new UniformGrid { Columns = 2 };
        foreach (bool horizontal in new[] { true, false })
        {
            string axis = horizontal ? "X" : "Y";
            var field = new DockPanel { Margin = new Thickness(horizontal ? 0 : 12, 0, 0, 0) };
            var input = new TextBox { MaxLength = 7, MinHeight = 32 };
            System.Windows.Automation.AutomationProperties.SetName(input, axis + " position");
            field.Children.Add(new TextBlock { Text = axis, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0) });
            field.Children.Add(input);
            row.Children.Add(field);
            void Sync()
            {
                var point = w.Position(kind);
                input.Text = (horizontal ? point.X : point.Y).ToString("0");
            }
            Sync();
            _syncDimensions += () => { if (!input.IsKeyboardFocusWithin) Sync(); };
            void Commit()
            {
                if (_building || w != Selected || kind != _kind || Root.WidgetsLocked || Design.Locked) return;
                var (x, y) = w.Position(kind);
                if (input.Text == (horizontal ? x : y).ToString("0")) return;
                if (int.TryParse(input.Text, out int value) && Math.Abs(value) <= 100000)
                {
                    w.Move(kind, horizontal ? value : x, horizontal ? y : value);
                    if (Frame is { } frame)
                    {
                        frame.RestorePosition();
                        w.Move(kind, frame.Window.Left, frame.Window.Top);
                        Design.Monitor = Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(frame.Window).Handle).DeviceName;
                    }
                    QueueSave();
                }
                Sync();
            }
            input.LostKeyboardFocus += (_, _) => Commit();
            input.KeyDown += (_, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Enter) { Commit(); e.Handled = true; }
                if (e.Key == System.Windows.Input.Key.Escape) { Sync(); e.Handled = true; }
            };
        }
        Field(Placement, "Desktop position", row);
    }
}
