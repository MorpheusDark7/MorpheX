using System.Windows;
using System.Windows.Controls;
using ComboBox = System.Windows.Controls.ComboBox;
using ComboBoxItem = System.Windows.Controls.ComboBoxItem;
using Application = System.Windows.Application;
using MorpheX.Core.Configuration;
using MorpheX.Services;
using MorpheX.Widgets;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Key = System.Windows.Input.Key;

namespace MorpheX;

// Data templates let the dropdown and its collapsed selection render independently.
public sealed class WidgetSwatch
{
    public string Label { get; set; } = "";
    public System.Windows.Media.Brush Color { get; set; } = System.Windows.Media.Brushes.Transparent;
    public override string ToString() => Label;
}

public partial class WidgetsPage : Page
{
    private bool _isInitializing = true;

    public WidgetsPage()
    {
        InitializeComponent();
        ClockFontCombo.ItemsSource = WidgetFonts.Clock;
        DayFontCombo.ItemsSource = WidgetFonts.Day;
        QuoteFontCombo.ItemsSource = WidgetFonts.Quote;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        if (app?.SettingsService != null)
        {
            app.SettingsService.SettingsChanged -= OnSettingsChanged;
            app.SettingsService.SettingsChanged += OnSettingsChanged;
        }

        var w = app?.SettingsService?.Settings?.Widgets;
        if (w != null)
        {
            PopulateControlsFromSettings(w);
        }
    }

    private void PopulateControlsFromSettings(WidgetSettings w)
    {
        _isInitializing = true;
        try
        {
            LockWidgetsToggle.IsChecked = w.WidgetsLocked;
            SelectComboItem(WidgetThemeCombo, w.WidgetTheme);

            // Clock
            ClockToggle.IsChecked       = w.ClockEnabled;
            ClockFormatCheck.IsChecked  = w.ClockIs24Hour;
            ClockDateCheck.IsChecked    = w.ClockShowDate;
            ClockSecondsCheck.IsChecked = w.ClockShowSeconds;
            ClockGlowCheck.IsChecked    = w.ClockGlow;
            ClockCardCheck.IsChecked    = w.ClockShowBackground;
            SelectComboItem(ClockSizeCombo,      w.ClockFontSize);
            SelectComboItem(ClockColorCombo,     w.ClockColorMode);
            ClockFontCombo.SelectedValue = w.ClockFontMode;
            SelectComboItem(ClockAlignmentCombo, w.ClockTextAlignment);
            SelectOpacityCombo(ClockOpacityCombo, w.ClockOpacity);

            // Day Name
            DayToggle.IsChecked     = w.DayEnabled;
            DayCardCheck.IsChecked  = w.DayShowBackground;
            DayGlowCheck.IsChecked  = w.DayGlow;
            SelectComboItem(DaySizeCombo,    w.DayFontSize);
            SelectComboItem(DayColorCombo,   w.DayColorMode);
            DayFontCombo.SelectedValue = w.DayFontMode;
            SelectComboItem(DayCaseCombo,    w.DayCaseMode);
            SelectComboItem(DaySpacingCombo, w.DaySpacingMode);
            SelectOpacityCombo(DayOpacityCombo, w.DayOpacity);
            DayCustomTextCheck.IsChecked = w.DayUseCustomText;
            DayCustomTextBox.Text        = w.DayCustomText ?? string.Empty;
            DayCustomTextPanel.Visibility = w.DayUseCustomText ? Visibility.Visible : Visibility.Collapsed;
            UpdateDayCustomCounter(w.DayCustomText?.Length ?? 0);

            // System Monitor (Simplicity Circles)
            SysMonToggle.IsChecked      = w.SystemMonitorEnabled;
            SysMonCardCheck.IsChecked   = w.SysMonShowBackground;
            SysMonCpuCheck.IsChecked    = w.SysMonShowCpu;
            SysMonRamCheck.IsChecked    = w.SysMonShowRam;
            SysMonGpuCheck.IsChecked    = w.SysMonShowGpu;
            SysMonDiskCheck.IsChecked   = w.SysMonShowDisk;
            SysMonLabelsCheck.IsChecked = w.SysMonShowLabels;
            SysMonGlowCheck.IsChecked   = w.SysMonGlow;
            SelectComboItem(SysMonSizeCombo,     w.SysMonSize);
            SelectComboItem(SysMonColorCombo,    w.SysMonColorMode);
            SelectComboItem(SysMonLayoutCombo,   w.SysMonOrientation);
            SelectOpacityCombo(SysMonOpacityCombo, w.SysMonOpacity);

            // Media & Visualizer
            MediaToggle.IsChecked       = w.MediaEnabled;
            MediaCardCheck.IsChecked    = w.MediaShowBackground;
            MediaDetailsCheck.IsChecked = w.MediaShowTrackDetails;
            MediaGlowCheck.IsChecked    = w.VisualizerGlow;
            SelectComboItem(VisualizerStyleCombo, w.VisualizerStyle);
            SelectComboItem(VisualizerColorCombo, w.VisualizerColorMode);
            SelectOpacityCombo(VisualizerOpacityCombo, w.VisualizerOpacity);
            VisualizerSensitivitySlider.Value = Math.Clamp(w.VisualizerSensitivity, 0.2, 3.0);
            VisualizerSensitivityText.Text = $"{w.VisualizerSensitivity:0.0}x";

            // Calendar
            CalendarToggle.IsChecked      = w.CalendarEnabled;
            CalendarCardCheck.IsChecked   = w.CalendarShowBackground;
            CalendarMondayCheck.IsChecked = w.CalendarStartOnMonday;
            SelectComboItem(CalendarSizeCombo,     w.CalendarFontSize);
            SelectComboItem(CalendarColorCombo,    w.CalendarColorMode);
            SelectOpacityCombo(CalendarOpacityCombo, w.CalendarOpacity);

            // Notes
            NotesToggle.IsChecked    = w.NotesEnabled;
            NotesCardCheck.IsChecked = w.NotesShowBackground;
            SelectComboItem(NotesSizeCombo,    w.NotesFontSize);
            SelectComboItem(NotesColorCombo,   w.NotesColorMode);
            SelectOpacityCombo(NotesOpacityCombo, w.NotesOpacity);

            // Quote
            QuoteToggle.IsChecked    = w.QuoteEnabled;
            QuoteCardCheck.IsChecked = w.QuoteShowBackground;
            QuoteFontCombo.SelectedValue = w.QuoteFontMode;
            SelectComboItem(QuoteSizeCombo,    w.QuoteFontSize);
            SelectComboItem(QuoteColorCombo,   w.QuoteColorMode);
            SelectOpacityCombo(QuoteOpacityCombo, w.QuoteOpacity);

            // Weather
            WeatherToggle.IsChecked  = w.WeatherEnabled;
            WeatherOptionsPanel.Visibility = w.WeatherEnabled ? Visibility.Visible : Visibility.Collapsed;
            SelectComboItem(WeatherUnitsCombo, w.WeatherUseFahrenheit ? 1 : 0);
            SelectComboItem(WeatherScaleCombo, w.WeatherScale);
            SelectComboItem(WeatherColorCombo, w.WeatherColorMode);
            SelectOpacityCombo(WeatherOpacityCombo, w.WeatherOpacity);
            WeatherHiLoCheck.IsChecked = w.WeatherShowHiLo;
            WeatherHumidityCheck.IsChecked = w.WeatherShowHumidity;
            WeatherWindCheck.IsChecked = w.WeatherShowWind;
            WeatherCardBgCheck.IsChecked = w.WeatherShowBackground;
            UpdateWeatherLocationStatusText(w);
        }
        finally
        {
            _isInitializing = false;
        }
    }

    private void OpenProfiles_Click(object sender, RoutedEventArgs e)
    {
        if (Application.Current.MainWindow is MainWindow mw)
        {
            mw.NavigateTo(typeof(ProfilesPage));
        }
    }

    private static void SelectComboItem(ComboBox combo, int value)
    {
        foreach (ComboBoxItem item in combo.Items)
        {
            if (item.Tag is string s && int.TryParse(s, out int v) && v == value)
            {
                combo.SelectedItem = item;
                return;
            }
        }
    }

    private static void SelectOpacityCombo(ComboBox? combo, double opacity)
    {
        if (combo == null) return;
        int target = (int)Math.Round(opacity * 100);
        foreach (ComboBoxItem item in combo.Items)
        {
            if (item.Tag is string s && int.TryParse(s, out int v) && Math.Abs(v - target) <= 5)
            {
                combo.SelectedItem = item;
                return;
            }
        }
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }

    // ── Master / Lock ────────────────────────────────────────────────────────

    private async void LockWidgetsToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Widgets.WidgetsLocked = LockWidgetsToggle.IsChecked == true;
        app.WidgetService.RefreshLockState();
        await app.SettingsService.SaveAsync();
    }

    private async void WidgetThemeCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        if (WidgetThemeCombo.SelectedItem is ComboBoxItem item &&
            int.TryParse(item.Tag?.ToString(), out int theme))
        {
            app.SettingsService.Settings.Widgets.WidgetTheme = theme;
            app.WidgetService.RefreshTheme();
            await app.SettingsService.SaveAsync();
        }
    }

    // ── Clock ────────────────────────────────────────────────────────────────

    private async void ClockToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Widgets.ClockEnabled = ClockToggle.IsChecked == true;
        app.WidgetService.ApplySettings();
        await app.SettingsService.SaveAsync();
    }

    private async void ClockSetting_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        if (ClockSizeCombo.SelectedItem is ComboBoxItem si && int.TryParse(si.Tag?.ToString(), out int sz))
            w.ClockFontSize = sz;
        if (ClockColorCombo.SelectedItem is ComboBoxItem ci && int.TryParse(ci.Tag?.ToString(), out int col))
            w.ClockColorMode = col;
        if (ClockFontCombo.SelectedValue is int font)
            w.ClockFontMode = font;
        if (ClockAlignmentCombo?.SelectedItem is ComboBoxItem alignment && int.TryParse(alignment.Tag?.ToString(), out int al))
            w.ClockTextAlignment = al;
        if (ClockOpacityCombo?.SelectedItem is ComboBoxItem oi && double.TryParse(oi.Tag?.ToString(), out double op))
            w.ClockOpacity = op / 100.0;

        app.WidgetService.RefreshClock();
        await app.SettingsService.SaveAsync();
    }

    private async void ClockOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        w.ClockIs24Hour       = ClockFormatCheck.IsChecked == true;
        w.ClockShowDate       = ClockDateCheck.IsChecked == true;
        w.ClockShowSeconds    = ClockSecondsCheck.IsChecked == true;
        w.ClockGlow           = ClockGlowCheck.IsChecked == true;
        w.ClockShowBackground = ClockCardCheck.IsChecked == true;

        app.WidgetService.RefreshClock();
        await app.SettingsService.SaveAsync();
    }

    // ── Day Name ─────────────────────────────────────────────────────────────

    private async void DayToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Widgets.DayEnabled = DayToggle.IsChecked == true;
        app.WidgetService.ApplySettings();
        await app.SettingsService.SaveAsync();
    }

    private async void DaySetting_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        if (DaySizeCombo.SelectedItem is ComboBoxItem si && int.TryParse(si.Tag?.ToString(), out int sz))
            w.DayFontSize = sz;
        if (DayColorCombo.SelectedItem is ComboBoxItem ci && int.TryParse(ci.Tag?.ToString(), out int col))
            w.DayColorMode = col;
        if (DayFontCombo.SelectedValue is int font)
            w.DayFontMode = font;
        if (DayCaseCombo.SelectedItem is ComboBoxItem cse && int.TryParse(cse.Tag?.ToString(), out int cs))
            w.DayCaseMode = cs;
        if (DaySpacingCombo.SelectedItem is ComboBoxItem sp && int.TryParse(sp.Tag?.ToString(), out int space))
            w.DaySpacingMode = space;
        if (DayOpacityCombo?.SelectedItem is ComboBoxItem oi && double.TryParse(oi.Tag?.ToString(), out double op))
            w.DayOpacity = op / 100.0;

        app.WidgetService.RefreshDay();
        await app.SettingsService.SaveAsync();
    }

    private async void DayOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        w.DayShowBackground = DayCardCheck.IsChecked == true;
        w.DayGlow           = DayGlowCheck.IsChecked == true;

        app.WidgetService.RefreshDay();
        await app.SettingsService.SaveAsync();
    }

    private async void DayCustomText_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        bool on = DayCustomTextCheck.IsChecked == true;
        w.DayUseCustomText = on;
        DayCustomTextPanel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;

        app.WidgetService.RefreshDay();
        await app.SettingsService.SaveAsync();
    }

    private async void DayCustomTextBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        string txt = DayCustomTextBox.Text;
        // Enforce 20-char safe limit in code too
        if (txt.Length > 20) { txt = txt[..20]; DayCustomTextBox.Text = txt; DayCustomTextBox.SelectionStart = 20; }
        w.DayCustomText = txt;
        UpdateDayCustomCounter(txt.Length);

        app.WidgetService.RefreshDay();
        await app.SettingsService.SaveAsync();
    }

    private void UpdateDayCustomCounter(int length)
    {
        DayCustomTextCounter.Text = $"{length}/20";
        DayCustomTextCounter.Foreground = length >= 18
            ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 146, 60))
            : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(96, 96, 128));
    }

    // ── System Monitor (Simplicity Circles) ───────────────────────────────────

    private async void SysMonToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Widgets.SystemMonitorEnabled = SysMonToggle.IsChecked == true;
        app.WidgetService.ApplySettings();
        await app.SettingsService.SaveAsync();
    }

    private async void SysMonSetting_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        if (SysMonSizeCombo.SelectedItem is ComboBoxItem si && int.TryParse(si.Tag?.ToString(), out int sz))
            w.SysMonSize = sz;
        if (SysMonColorCombo.SelectedItem is ComboBoxItem ci && int.TryParse(ci.Tag?.ToString(), out int col))
            w.SysMonColorMode = col;
        if (SysMonLayoutCombo.SelectedItem is ComboBoxItem li && int.TryParse(li.Tag?.ToString(), out int lay))
            w.SysMonOrientation = lay;
        if (SysMonOpacityCombo?.SelectedItem is ComboBoxItem oi && double.TryParse(oi.Tag?.ToString(), out double op))
            w.SysMonOpacity = op / 100.0;

        app.WidgetService.RefreshSysMon();
        await app.SettingsService.SaveAsync();
    }

    private async void SysMonOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        w.SysMonShowBackground = SysMonCardCheck.IsChecked == true;
        w.SysMonShowCpu        = SysMonCpuCheck.IsChecked == true;
        w.SysMonShowRam        = SysMonRamCheck.IsChecked == true;
        w.SysMonShowGpu        = SysMonGpuCheck.IsChecked == true;
        w.SysMonShowDisk       = SysMonDiskCheck.IsChecked == true;
        w.SysMonShowLabels     = SysMonLabelsCheck.IsChecked == true;
        w.SysMonGlow           = SysMonGlowCheck.IsChecked == true;

        app.WidgetService.RefreshSysMon();
        await app.SettingsService.SaveAsync();
    }

    // ── Audio Visualizer & Media ─────────────────────────────────────────────

    private async void MediaToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Widgets.MediaEnabled = MediaToggle.IsChecked == true;
        app.WidgetService.ApplySettings();
        await app.SettingsService.SaveAsync();
    }

    private async void VisualizerSensitivitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (VisualizerSensitivityText != null)
            VisualizerSensitivityText.Text = $"{e.NewValue:0.0}x";

        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Widgets.VisualizerSensitivity = Math.Round(e.NewValue, 2);
        app.WidgetService.RefreshMedia();
        await app.SettingsService.SaveAsync();
    }

    private async void MediaSetting_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        if (VisualizerStyleCombo.SelectedItem is ComboBoxItem si && int.TryParse(si.Tag?.ToString(), out int st))
            w.VisualizerStyle = st;
        if (VisualizerColorCombo.SelectedItem is ComboBoxItem ci && int.TryParse(ci.Tag?.ToString(), out int col))
            w.VisualizerColorMode = col;
        if (VisualizerOpacityCombo?.SelectedItem is ComboBoxItem oi && double.TryParse(oi.Tag?.ToString(), out double op))
            w.VisualizerOpacity = op / 100.0;

        app.WidgetService.RefreshMedia();
        await app.SettingsService.SaveAsync();
    }

    private async void MediaOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        w.MediaShowBackground   = MediaCardCheck.IsChecked == true;
        w.MediaShowTrackDetails = MediaDetailsCheck.IsChecked == true;
        w.VisualizerGlow        = MediaGlowCheck.IsChecked == true;

        app.WidgetService.RefreshMedia();
        await app.SettingsService.SaveAsync();
    }

    // ── Calendar, Notes, Quote ───────────────────────────────────────────────

    private async void CalendarToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Widgets.CalendarEnabled = CalendarToggle.IsChecked == true;
        app.WidgetService.ApplySettings();
        await app.SettingsService.SaveAsync();
    }

    private async void CalendarSetting_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        if (CalendarSizeCombo?.SelectedItem is ComboBoxItem si && int.TryParse(si.Tag?.ToString(), out int sz))
            w.CalendarFontSize = sz;
        if (CalendarColorCombo?.SelectedItem is ComboBoxItem ci && int.TryParse(ci.Tag?.ToString(), out int col))
            w.CalendarColorMode = col;
        if (CalendarOpacityCombo?.SelectedItem is ComboBoxItem oi && double.TryParse(oi.Tag?.ToString(), out double op))
            w.CalendarOpacity = op / 100.0;

        app.WidgetService.RefreshCalendar();
        await app.SettingsService.SaveAsync();
    }

    private async void CalendarOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        w.CalendarShowBackground = CalendarCardCheck.IsChecked == true;
        w.CalendarStartOnMonday  = CalendarMondayCheck.IsChecked == true;

        app.WidgetService.RefreshCalendar();
        await app.SettingsService.SaveAsync();
    }

    private async void NotesToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Widgets.NotesEnabled = NotesToggle.IsChecked == true;
        app.WidgetService.ApplySettings();
        await app.SettingsService.SaveAsync();
    }

    private async void NotesSetting_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        if (NotesSizeCombo?.SelectedItem is ComboBoxItem si && int.TryParse(si.Tag?.ToString(), out int sz))
            w.NotesFontSize = sz;
        if (NotesColorCombo?.SelectedItem is ComboBoxItem ci && int.TryParse(ci.Tag?.ToString(), out int col))
            w.NotesColorMode = col;
        if (NotesOpacityCombo?.SelectedItem is ComboBoxItem oi && double.TryParse(oi.Tag?.ToString(), out double op))
            w.NotesOpacity = op / 100.0;

        app.WidgetService.RefreshNotes();
        await app.SettingsService.SaveAsync();
    }

    private async void NotesOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        w.NotesShowBackground = NotesCardCheck.IsChecked == true;

        app.WidgetService.RefreshNotes();
        await app.SettingsService.SaveAsync();
    }

    private async void QuoteToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Widgets.QuoteEnabled = QuoteToggle.IsChecked == true;
        app.WidgetService.ApplySettings();
        await app.SettingsService.SaveAsync();
    }

    private async void QuoteSetting_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        if (QuoteFontCombo.SelectedValue is int font)
            w.QuoteFontMode = font;
        if (QuoteSizeCombo?.SelectedItem is ComboBoxItem si && int.TryParse(si.Tag?.ToString(), out int sz))
            w.QuoteFontSize = sz;
        if (QuoteColorCombo?.SelectedItem is ComboBoxItem ci && int.TryParse(ci.Tag?.ToString(), out int col))
            w.QuoteColorMode = col;
        if (QuoteOpacityCombo?.SelectedItem is ComboBoxItem oi && double.TryParse(oi.Tag?.ToString(), out double op))
            w.QuoteOpacity = op / 100.0;

        app.WidgetService.RefreshQuote();
        await app.SettingsService.SaveAsync();
    }

    private async void QuoteOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        w.QuoteShowBackground = QuoteCardCheck.IsChecked == true;

        app.WidgetService.RefreshQuote();
        await app.SettingsService.SaveAsync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        if (app?.SettingsService != null)
        {
            app.SettingsService.SettingsChanged -= OnSettingsChanged;
        }
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (_isInitializing) return;
            var app = (App)Application.Current;
            var w = app?.SettingsService?.Settings?.Widgets;
            if (w != null)
            {
                PopulateControlsFromSettings(w);
            }
        });
    }

    private async void WeatherToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        bool enabled = WeatherToggle.IsChecked == true;
        app.SettingsService.Settings.Widgets.WeatherEnabled = enabled;
        WeatherOptionsPanel.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        app.WidgetService.ApplySettings();
        await app.SettingsService.SaveAsync();
    }

    private void UpdateWeatherLocationStatusText(WidgetSettings w)
    {
        if (WeatherLocationStatusText == null) return;
        if (!string.IsNullOrEmpty(w.WeatherLocationName))
        {
            WeatherLocationStatusText.Text = $"Current: {w.WeatherLocationName} ({w.WeatherLat:F2}°, {w.WeatherLon:F2}°)";
        }
        else if (w.WeatherLat != 0 || w.WeatherLon != 0)
        {
            WeatherLocationStatusText.Text = $"Current: ({w.WeatherLat:F2}°, {w.WeatherLon:F2}°)";
        }
        else
        {
            WeatherLocationStatusText.Text = "Choose a city or use Windows location.";
        }
    }

    private async void WeatherOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var w = app.SettingsService.Settings.Widgets;

        if (WeatherUnitsCombo?.SelectedItem is ComboBoxItem ui && int.TryParse(ui.Tag?.ToString(), out int u))
            w.WeatherUseFahrenheit = u == 1;

        if (WeatherScaleCombo?.SelectedItem is ComboBoxItem sc && int.TryParse(sc.Tag?.ToString(), out int s))
            w.WeatherScale = s;

        if (WeatherHiLoCheck != null)
            w.WeatherShowHiLo = WeatherHiLoCheck.IsChecked == true;

        if (WeatherHumidityCheck != null)
            w.WeatherShowHumidity = WeatherHumidityCheck.IsChecked == true;

        if (WeatherWindCheck != null)
            w.WeatherShowWind = WeatherWindCheck.IsChecked == true;

        if (WeatherCardBgCheck != null)
            w.WeatherShowBackground = WeatherCardBgCheck.IsChecked == true;

        if (WeatherColorCombo?.SelectedItem is ComboBoxItem ci && int.TryParse(ci.Tag?.ToString(), out int col))
            w.WeatherColorMode = col;

        if (WeatherOpacityCombo?.SelectedItem is ComboBoxItem oi && double.TryParse(oi.Tag?.ToString(), out double op))
            w.WeatherOpacity = op / 100.0;

        app.WidgetService.RefreshWeather();
        await app.SettingsService.SaveAsync();
    }

    private async void WeatherSearchBtn_Click(object sender, RoutedEventArgs e)
    {
        string city = WeatherLocationInput.Text.Trim();
        if (city.Length > 0 && WeatherSearchBtn.IsEnabled)
            await SetWeatherLocationAsync(city);
    }

    private void WeatherLocationInput_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            WeatherSearchBtn_Click(sender, e);
        }
    }

    private async void WeatherAutoDetectBtn_Click(object sender, RoutedEventArgs e)
    {
        await SetWeatherLocationAsync(null);
    }

    private async Task SetWeatherLocationAsync(string? city)
    {
        var app = (App)Application.Current;
        if (app.WidgetService.Weather is not { } weather) return;
        WeatherSearchBtn.IsEnabled = WeatherAutoDetectBtn.IsEnabled = false;
        WeatherLocationStatusText.Text = "Finding location…";
        try
        {
            if (await weather.SetLocationAsync(city, Window.GetWindow(this)))
            {
                WeatherLocationInput.Clear();
                UpdateWeatherLocationStatusText(app.SettingsService.Settings.Widgets);
            }
            else
            {
                WeatherLocationStatusText.Text = "Location unchanged. Try another city or check Windows location access.";
            }
        }
        finally
        {
            WeatherSearchBtn.IsEnabled = WeatherAutoDetectBtn.IsEnabled = true;
        }
    }

    private void ClearLocation_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        app.WidgetService.Weather?.ClearLocation();
        WeatherLocationInput.Clear();
        UpdateWeatherLocationStatusText(app.SettingsService.Settings.Widgets);
    }
}
