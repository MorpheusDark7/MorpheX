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
        var heading = new TextBlock { Text = text };
        heading.SetResourceReference(StyleProperty, "SectionHeaderStyle");
        panel.Children.Add(heading);
    }

    private static void Field(Panel panel, string label, FrameworkElement element)
    {
        var row = new DockPanel { Margin = new Thickness(0, 5, 8, 5) };
        var text = new TextBlock { Text = label, Width = 168, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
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

    private void Input(Panel panel, string label, string value, Action<string> apply, bool multi = false)
    {
        var input = new TextBox
        {
            Text = value,
            AcceptsReturn = multi,
            Height = multi ? 110 : 34,
            VerticalScrollBarVisibility = multi ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden,
            TextWrapping = multi ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MaxLength = multi ? 4096 : 60
        };
        input.TextChanged += (_, _) => { apply(input.Text); Changed(); };
        Field(panel, label, input);
    }

    private void Range(Panel panel, string label, double value, double min, double max, double step, Action<double> apply)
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
            apply(next);
            Changed();
        };
        box.Children.Add(slider);
        Field(panel, label, box);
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
        if (_kind >= K.Focus)
        {
            Heading(ToolOptions, "Content");
            Input(ToolOptions, "Title", d.Title, v => d.Title = v);
        }
        switch (_kind)
        {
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
                Heading(ToolOptions, "Upcoming events");
                Input(ToolOptions, "YYYY-MM-DD and title, one per line", d.Items, v => d.Items = v, true);
                break;
            case K.Quote:
                Input(ToolOptions, "One quote per line", d.CustomQuotes, v => d.CustomQuotes = v, true);
                Range(ToolOptions, "Rotate every (min) · 0 off", d.RotationMinutes, 0, 120, 1, v => d.RotationMinutes = (int)v);
                break;
            case K.Weather:
                Toggle(ToolOptions, "Five-day outlook", d.Forecast, v => d.Forecast = v);
                Toggle(ToolOptions, "Compact", d.Compact, v => d.Compact = v);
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
            Toggle(Advanced, "Match wallpaper contrast", d.AutoContrast, v => d.AutoContrast = v);
            Input(Advanced, "Text color · #RRGGBB", d.Ink, v => d.Ink = v.Trim());
            Input(Advanced, "Gradient end", d.Gradient, v => d.Gradient = v.Trim());
            if (_kind != K.Quote)
            {
                Range(Advanced, "Letter spacing (%)", (d.Tracking ?? (_kind == K.Day ? .14 : 0)) * 100, 0, 80, 1, v => d.Tracking = v / 100);
                Range(Advanced, "Line spacing", d.LineGap, -10, 35, 1, v => d.LineGap = v);
                Toggle(Advanced, "Vertical", d.Vertical, v => d.Vertical = v);
            }
        }
        if (_kind == K.Clock)
        {
            var faces = _fonts.Select(f => (f.Key, f.Name));
            Choose(Advanced, "Minutes", faces.Prepend(("", "Match hours")), d.MinuteFont, v => d.MinuteFont = v);
            Choose(Advanced, "Date", faces.Prepend(("", "Segoe UI")), d.DateFont, v => d.DateFont = v);
            Range(Advanced, "Minute opacity", d.MinuteOpacity, .05, 1, .05, v => d.MinuteOpacity = v);
            Range(Advanced, "Date opacity", d.DateOpacity, .05, 1, .05, v => d.DateOpacity = v);
            Range(Advanced, "Outline", d.Outline, 0, 4, .25, v => d.Outline = v);
            Range(Advanced, "Shadow", d.Shadow, 0, 25, 1, v => d.Shadow = v);
            Range(Advanced, "Corner radius", d.Radius, 0, 50, 1, v => d.Radius = v);
            Range(Advanced, "Card opacity", d.PanelOpacity, 0, 1, .05, v => d.PanelOpacity = v);
            Heading(Advanced, "Time and date");
            Choose(Advanced, "Time zone", TimeZoneInfo.GetSystemTimeZones().Select(z => (z.Id, z.DisplayName)).Prepend(("", "Local time")), d.TimeZone, v => d.TimeZone = v);
            Input(Advanced, "Separator", d.Separator, v => d.Separator = v[..Math.Min(4, v.Length)]);
            Input(Advanced, "Date format", d.DateFormat, v => d.DateFormat = v);
            Toggle(Advanced, "Leading zero", d.PadHours, v => d.PadHours = v);
        }
        Heading(Placement, "Position and size");
        if (_kind is K.Media or K.Notes)
        {
            bool notes = _kind == K.Notes;
            Range(Placement, "Width", notes ? Selected.NotesWidth : Selected.MediaWidth, notes ? 140 : 240, 1600, 1, v =>
            {
                if (notes) Selected.NotesWidth = v; else Selected.MediaWidth = v;
                if (Frame != null) Frame.Window.Width = v;
            });
            Range(Placement, "Height", notes ? Selected.NotesHeight : Selected.MediaHeight, notes ? 100 : 110, 1100, 1, v =>
            {
                if (notes) Selected.NotesHeight = v; else Selected.MediaHeight = v;
                if (Frame != null) Frame.Window.Height = v;
            });
        }
        else Range(Placement, "Scale (%)", Math.Round(d.Scale * 100), 35, 300, 1, v => d.Scale = v / 100);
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
