using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using MorpheX.Core.Configuration;
using MorpheX.Core.Models;
using ComboBox = System.Windows.Controls.ComboBox;
using Button = Wpf.Ui.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;

namespace MorpheX;

public partial class PerformancePage : Page
{
    private static App Host => (App)System.Windows.Application.Current;
    private static AppSettings Settings => Host.SettingsService.Settings;
    private static PerformanceSettings Rules => Settings.Performance;
    private static readonly string[] Conditions =
        ["Never", "Fullscreen apps", "Fullscreen or maximized", "Any app in front", "Screen fully covered"];
    private bool _syncing;

    public PerformancePage()
    {
        InitializeComponent();
        WindowRule.ItemsSource = Conditions;
        WindowRule.SelectionChanged += (_, _) =>
        {
            if (_syncing || WindowRule.SelectedIndex < 0) return;
            Rules.PauseRule = (PauseRule)WindowRule.SelectedIndex;
            Save();
        };
        Loaded += (_, _) =>
        {
            ((ScrollViewer)Content).ScrollToTop();
            RefreshMode();
            ShowDisplays();
            ShowApps();
            Host.MonitorService.MonitorsChanged += DisplaysChanged;
        };
        Unloaded += (_, _) => Host.MonitorService.MonitorsChanged -= DisplaysChanged;
    }

    private void DisplaysChanged(object? sender, EventArgs e) =>
        Dispatcher.InvokeAsync(() => { if (IsLoaded) ShowDisplays(); });

    private void RefreshMode()
    {
        _syncing = true;
        Efficiency.IsChecked = Rules.Preset == PerformancePreset.MaximumEfficiency;
        Balanced.IsChecked = Rules.Preset == PerformancePreset.Balanced;
        Quality.IsChecked = Rules.Preset == PerformancePreset.MaximumQuality;
        ModeStatus.Text = Rules.Preset switch
        {
            PerformancePreset.Balanced => "Recommended",
            PerformancePreset.Custom => "Custom",
            _ => ""
        };
        Summary.Text = Rules.Preset switch
        {
            PerformancePreset.MaximumEfficiency => "Pauses while you work in any app, even in a small window.",
            PerformancePreset.Balanced => "Pauses behind fullscreen or maximized apps and on battery power.",
            PerformancePreset.MaximumQuality => "Keeps motion on battery and behind maximized windows. Pauses for fullscreen apps and energy saver.",
            _ => "Your pause rules are active. Choose a mode to restore its defaults."
        };
        WindowRule.SelectedIndex = (int)Rules.PauseRule;
        Battery.IsChecked = Rules.PauseOnBattery;
        Saver.IsChecked = Rules.PauseOnEnergySaver;
        Resume.IsChecked = Settings.Playback.ResumeFromPreviousPosition;
        Acceleration.IsChecked = Settings.Playback.HardwareAcceleration;
        _syncing = false;
    }

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        Rules.ApplyPreset(sender == Efficiency ? PerformancePreset.MaximumEfficiency :
            sender == Quality ? PerformancePreset.MaximumQuality : PerformancePreset.Balanced);
        Save();
    }

    private void Option_Click(object sender, RoutedEventArgs e)
    {
        Rules.PauseOnBattery = Battery.IsChecked == true;
        Rules.PauseOnEnergySaver = Saver.IsChecked == true;
        Settings.Playback.ResumeFromPreviousPosition = Resume.IsChecked == true;
        Save();
    }

    private async void Acceleration_Click(object sender, RoutedEventArgs e)
    {
        Acceleration.IsEnabled = false;
        try
        {
            Settings.Playback.HardwareAcceleration = Acceleration.IsChecked == true;
            await Host.SettingsService.SaveAsync();
            await Host.WallpaperService.ReloadActiveWallpapersAsync();
            Host.PlaybackService?.PollNow();
        }
        finally { Acceleration.IsEnabled = true; }
    }

    private void ShowDisplays()
    {
        DisplayRows.Children.Clear();
        var displays = Host.MonitorService.Monitors;
        var overrides = Settings.MonitorAssignments;
        bool customized = displays.Any(d => overrides.GetValueOrDefault(d.DeviceId)?.PauseRule != null);
        if (displays.Count < 2 && !customized) return;

        var list = new StackPanel();
        DisplayRows.Children.Add(new Expander
        {
            Header = "Per-display rules", Content = list, IsExpanded = customized, Margin = new Thickness(0, 10, 0, 0),
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch
        });
        int index = 0;
        foreach (var display in displays)
        {
            string id = display.DeviceId;
            var value = overrides.GetValueOrDefault(id)?.PauseRule;
            var combo = AddRow(list, $"Display {++index} · {display.DisplayName}",
                ["Use default", .. Conditions], value.HasValue ? 1 + (int)value : 0);
            combo.SelectionChanged += (_, _) =>
            {
                if (!overrides.TryGetValue(id, out var assignment))
                    overrides[id] = assignment = new MonitorAssignment();
                assignment.PauseRule = combo.SelectedIndex <= 0 ? null : (PauseRule)(combo.SelectedIndex - 1);
                Save();
            };
        }
    }

    private void AddApp_Click(object sender, RoutedEventArgs e)
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Title = "Choose an app", Filter = "Applications (*.exe)|*.exe" };
        if (picker.ShowDialog(Window.GetWindow(this)) != true) return;
        string name = Path.GetFileName(picker.FileName);
        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return;
        if (!Rules.AppRules.Keys.Contains(name, StringComparer.OrdinalIgnoreCase))
            Rules.AppRules[name] = AppPlaybackAction.Pause;
        ShowApps(name);
        Save();
    }

    private void ShowApps(string? focus = null)
    {
        AppRows.Children.Clear();
        Rules.AppRules ??= new();
        foreach (var (name, action) in Rules.AppRules.OrderBy(pair => pair.Key))
        {
            var remove = new Button { Content = "Remove", Margin = new Thickness(8, 0, 0, 0) };
            AutomationProperties.SetName(remove, "Remove rule for " + name);
            remove.Click += (_, _) =>
            {
                Rules.AppRules.Remove(name);
                ShowApps();
                Save();
            };
            var combo = AddRow(AppRows, name, ["Pause", "Keep playing", "Play muted"], (int)action, remove);
            combo.SelectionChanged += (_, _) =>
            {
                Rules.AppRules[name] = (AppPlaybackAction)combo.SelectedIndex;
                Save();
            };
            if (name.Equals(focus, StringComparison.OrdinalIgnoreCase)) combo.Focus();
        }
    }

    private ComboBox AddRow(StackPanel panel, string name, string[] items, int selected, Button? remove = null)
    {
        var row = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        if (remove != null)
        {
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);
        }
        var combo = new ComboBox { ItemsSource = items, SelectedIndex = selected, Width = remove == null ? 230 : 156 };
        AutomationProperties.SetName(combo, name);
        DockPanel.SetDock(combo, Dock.Right);
        row.Children.Add(combo);
        row.Children.Add(new TextBlock { Text = name, Style = (Style)FindResource("Label") });
        panel.Children.Add(row);
        return combo;
    }

    private void Save()
    {
        RefreshMode();
        Host.PlaybackService?.PollNow();
        _ = Host.SettingsService.SaveAsync();
    }
}
