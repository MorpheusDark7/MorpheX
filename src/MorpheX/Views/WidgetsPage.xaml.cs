using System.Windows;
using System.Windows.Controls;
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
        SetupGallery();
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
            ShowGallery();
        }
    }

    private void PopulateControlsFromSettings(WidgetSettings w)
    {
        _isInitializing = true;
        try
        {
            LockWidgetsToggle.IsChecked = Root.WidgetsLocked;
            WidgetThemeCombo.SelectedIndex = Root.WidgetTheme;
            WeatherOptionsPanel.Visibility = _kind == WidgetKind.Weather ? Visibility.Visible : Visibility.Collapsed;
            if (_kind == WidgetKind.Weather)
            {
                UpdateWeatherLocationStatusText(w);
                if (!w.WeatherEnabled)
                    WeatherLocationStatusText.Text = "Add Weather to the desktop to set a location.";
                WeatherLocationInput.IsEnabled = WeatherSearchBtn.IsEnabled = WeatherAutoDetectBtn.IsEnabled = w.WeatherEnabled;
            }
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

    private void LockWidgetsToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.WidgetService.LockAll(LockWidgetsToggle.IsChecked == true);
        QueueSave();
    }

    private void WidgetThemeCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        if (WidgetThemeCombo.SelectedItem is ComboBoxItem item &&
            int.TryParse(item.Tag?.ToString(), out int theme))
        {
            app.SettingsService.Settings.Widgets.WidgetTheme = theme;
            app.WidgetService.RefreshTheme();
            QueueSave();
        }
    }

    private void Placement_Click(object sender, RoutedEventArgs e) => Scroll.ScrollToEnd();

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        FlushSave();
        Preview.Content = null;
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
            if (!IsLoaded || _isInitializing) return;
            if (_profile != Host.ProfileService.ActiveProfileId) { ShowGallery(); return; }
            if (Gallery.Visibility == Visibility.Visible)
            {
                if (LockWidgetsToggle.IsChecked != Root.WidgetsLocked) PopulateControlsFromSettings(Root);
                UpdateBadges();
                return;
            }
            if (_lockToggle != null) _lockToggle.IsChecked = Root.WidgetsLocked || Design.Locked;
            _building = true;
            try { _syncDimensions?.Invoke(); }
            finally { _building = false; }
            if (_kind == WidgetKind.Weather && WeatherLocationInput.IsEnabled != Selected.WeatherEnabled)
                PopulateControlsFromSettings(Selected);
            VisibilityButton.Content = Selected.Enabled(_kind) ? "Hide widget" : "Add to desktop";
        });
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
        if (app.WidgetService.WeatherFor(Selected) is not { } weather) return;
        WeatherSearchBtn.IsEnabled = WeatherAutoDetectBtn.IsEnabled = false;
        WeatherLocationStatusText.Text = "Finding location…";
        try
        {
            if (await weather.SetLocationAsync(city, Window.GetWindow(this)))
            {
                WeatherLocationInput.Clear();
                UpdateWeatherLocationStatusText(Selected);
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
        app.WidgetService.WeatherFor(Selected)?.ClearLocation();
        WeatherLocationInput.Clear();
        UpdateWeatherLocationStatusText(Selected);
    }
}
