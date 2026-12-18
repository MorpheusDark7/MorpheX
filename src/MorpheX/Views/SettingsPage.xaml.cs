using System.Reflection;
using System.Diagnostics;
using System.Text;
using System.IO;
using Clipboard = System.Windows.Clipboard;
using MessageBox = System.Windows.MessageBox;
using System.Windows;
using Application = System.Windows.Application;
using System.Windows.Controls;
using System.Windows.Input;
using MorpheX.Core.Configuration;
using MorpheX.Core.Models;
using MorpheX.Core.Services;
using MorpheX.Views;
using Serilog;

namespace MorpheX;

public partial class SettingsPage : Page
{
    private bool _isInitializing = true;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void ResetApp_Click(object sender, RoutedEventArgs e)
    {
        if (new ResetDialog(Window.GetWindow(this)).ShowDialog() != true) return;
        try { ((App)Application.Current).ResetAndRestart(); }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not start factory reset");
            ModernDialogWindow.Error("Factory reset", "Could not reset MorpheX",
                "Check that the app data folders are accessible and contain no links or read-only files.");
        }
    }

    private void Privacy_Click(object sender, RoutedEventArgs e) => OpenDocument("privacy-policy.html");

    private void Licenses_Click(object sender, RoutedEventArgs e) => OpenDocument("THIRD-PARTY-NOTICES.txt");

    private static void OpenDocument(string name)
    {
        string path = Path.Combine(AppContext.BaseDirectory, name);
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not open {Document}", name);
            ModernDialogWindow.Error("Document unavailable", "Could not open the file", path);
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _isInitializing = true;

        var app = (App)Application.Current;
        var settings = app.SettingsService.Settings;

        StartWithWindowsToggle.IsChecked = app.StartupService.IsRegistered;
        StartMinimizedToggle.IsChecked = settings.General.StartMinimized;
        CheckForUpdatesToggle.IsChecked = settings.General.CheckForUpdates;

        string currentTheme = settings.Appearance.Theme ?? "System";
        foreach (ComboBoxItem item in ThemeModeCombo.Items)
        {
            if (string.Equals((string)item.Tag, currentTheme, StringComparison.OrdinalIgnoreCase))
            {
                ThemeModeCombo.SelectedItem = item;
                break;
            }
        }
        if (ThemeModeCombo.SelectedItem == null && ThemeModeCombo.Items.Count > 0)
        {
            ThemeModeCombo.SelectedIndex = 0;
        }

        HardwareAccelerationToggle.IsChecked = settings.Playback.HardwareAcceleration;
        WindowsPlayerToggle.IsChecked = settings.Playback.UseWindowsPlayer;
        var currentRule = settings.Performance.PauseRule.ToString();
        foreach (ComboBoxItem item in PauseRuleCombo.Items)
        {
            if ((string)item.Tag == currentRule)
            {
                PauseRuleCombo.SelectedItem = item;
                break;
            }
        }
        UnloadCombo.SelectedValue = settings.Performance.UnloadPausedAfter.ToString();
        PauseBatteryToggle.IsChecked = settings.Performance.PauseOnBattery;
        ResumePositionToggle.IsChecked = settings.Playback.ResumeFromPreviousPosition;

        PlaylistEnabledToggle.IsChecked = settings.Playlist.Enabled;
        string currentInterval = settings.Playlist.IntervalMinutes.ToString();
        foreach (ComboBoxItem item in PlaylistIntervalCombo.Items)
        {
            if ((string)item.Tag == currentInterval)
            {
                PlaylistIntervalCombo.SelectedItem = item;
                break;
            }
        }
        if (PlaylistIntervalCombo.SelectedItem == null && PlaylistIntervalCombo.Items.Count > 4)
        {
            PlaylistIntervalCombo.SelectedIndex = 4;
        }

        string currentSource = settings.Playlist.Source.ToString();
        foreach (ComboBoxItem item in PlaylistSourceCombo.Items)
        {
            if ((string)item.Tag == currentSource)
            {
                PlaylistSourceCombo.SelectedItem = item;
                break;
            }
        }


        string currentOrder = settings.Playlist.Order.ToString();
        foreach (ComboBoxItem item in PlaylistOrderCombo.Items)
        {
            if ((string)item.Tag == currentOrder)
            {
                PlaylistOrderCombo.SelectedItem = item;
                break;
            }
        }

        PlaylistStartupToggle.IsChecked = settings.Playlist.ChangeOnStartup;
        PlaylistSkipPausedToggle.IsChecked = settings.Playlist.SkipWhenPaused;

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = $"Version {version?.ToString(3) ?? "1.3.0"}";

        if (app.AvailableUpdate != null && _pendingUpdate == null && CheckUpdatesBtn.IsEnabled)
        {
            ShowUpdateCard(app.AvailableUpdate);
        }

        _isInitializing = false;
    }

    #region General
    private async void StartWithWindowsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.General.StartWithWindows = StartWithWindowsToggle.IsChecked == true;

        if (StartWithWindowsToggle.IsChecked == true)
            app.StartupService.Register(app.SettingsService.Settings.General.StartMinimized);
        else
            app.StartupService.Unregister();

        await app.SettingsService.SaveAsync();
    }

    private async void StartMinimizedToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.General.StartMinimized = StartMinimizedToggle.IsChecked == true;
        if (StartWithWindowsToggle.IsChecked == true)
            app.StartupService.Register(app.SettingsService.Settings.General.StartMinimized);
        await app.SettingsService.SaveAsync();
    }

    private async void CheckForUpdatesToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.General.CheckForUpdates = CheckForUpdatesToggle.IsChecked == true;
        await app.SettingsService.SaveAsync();
    }

    private async void ThemeModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (ThemeModeCombo.SelectedItem is ComboBoxItem item && item.Tag is string mode)
        {
            var app = (App)Application.Current;
            app.SettingsService.Settings.Appearance.Theme = mode;
            await app.SettingsService.SaveAsync();
            Services.ThemeService.ApplyTheme(mode);
        }
    }
    #endregion

    #region Performance
    private async void Decoder_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        var playback = app.SettingsService.Settings.Playback;
        playback.HardwareAcceleration = HardwareAccelerationToggle.IsChecked == true;
        playback.UseWindowsPlayer = WindowsPlayerToggle.IsChecked == true;
        await app.SettingsService.SaveAsync();

        Log.Information("Video playback preference changed. Reloading wallpapers.");
        await app.WallpaperService.ReloadActiveWallpapersAsync();
        app.PlaybackService.PollNow();
    }

    private async void UnloadCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || !Enum.TryParse<UnloadDelay>(UnloadCombo.SelectedValue as string, out var delay)) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Performance.UnloadPausedAfter = delay;
        await app.SettingsService.SaveAsync();
        app.PlaybackService.PollNow();
    }

    private async void PauseRuleCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (PauseRuleCombo.SelectedItem is ComboBoxItem selected && selected.Tag is string tag)
        {
            var app = (App)Application.Current;
            if (Enum.TryParse<PauseRule>(tag, out var rule))
            {
                app.SettingsService.Settings.Performance.PauseRule = rule;
                await app.SettingsService.SaveAsync();
                Log.Information("Pause rule changed to: {Rule}", rule);
                app.PlaybackService.PollNow();
            }
        }
    }

    private async void PauseBatteryToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Performance.PauseOnBattery = PauseBatteryToggle.IsChecked == true;
        await app.SettingsService.SaveAsync();
        app.PlaybackService.PollNow();
    }

    private async void ResumePositionToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Playback.ResumeFromPreviousPosition = ResumePositionToggle.IsChecked == true;
        await app.SettingsService.SaveAsync();
    }
    #endregion

    #region Playlist & Auto-Rotation
    private async void PlaylistEnabledToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Playlist.Enabled = PlaylistEnabledToggle.IsChecked == true;
        await app.SettingsService.SaveAsync();
        app.PlaylistService.UpdateSettings(triggerChangeOnStartup: false);
    }

    private async void PlaylistIntervalCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (PlaylistIntervalCombo.SelectedItem is ComboBoxItem item && int.TryParse((string)item.Tag, out int minutes))
        {
            var app = (App)Application.Current;
            app.SettingsService.Settings.Playlist.IntervalMinutes = minutes;
            await app.SettingsService.SaveAsync();
            app.PlaylistService.UpdateSettings(triggerChangeOnStartup: false);
        }
    }

    private async void PlaylistSourceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (PlaylistSourceCombo.SelectedItem is ComboBoxItem item && Enum.TryParse<PlaylistSource>((string)item.Tag, out var src))
        {
            var app = (App)Application.Current;
            app.SettingsService.Settings.Playlist.Source = src;
            await app.SettingsService.SaveAsync();
            app.PlaylistService.UpdateSettings(triggerChangeOnStartup: false);
        }
    }

    private async void PlaylistOrderCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (PlaylistOrderCombo.SelectedItem is ComboBoxItem item && Enum.TryParse<PlaylistOrder>((string)item.Tag, out var order))
        {
            var app = (App)Application.Current;
            app.SettingsService.Settings.Playlist.Order = order;
            await app.SettingsService.SaveAsync();
        }
    }

    private async void PlaylistStartupToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Playlist.ChangeOnStartup = PlaylistStartupToggle.IsChecked == true;
        await app.SettingsService.SaveAsync();
    }

    private async void PlaylistSkipPausedToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        var app = (App)Application.Current;
        app.SettingsService.Settings.Playlist.SkipWhenPaused = PlaylistSkipPausedToggle.IsChecked == true;
        await app.SettingsService.SaveAsync();
    }

    private async void RotateNowBtn_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        await app.PlaylistService.TriggerNextWallpaperAsync();
    }
    #endregion

    #region Global Keybinds
    private void OpenKeybinds_Click(object sender, RoutedEventArgs e)
    {
        if (Application.Current.MainWindow is MainWindow mw)
        {
            mw.NavigateTo(typeof(KeybindsPage));
        }
    }
    #endregion



    #region Diagnostics
    private void OpenLogsButton_Click(object sender, RoutedEventArgs e)
    {
        var logDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MorpheX", "logs");
        Directory.CreateDirectory(logDirectory);
        Process.Start(new ProcessStartInfo { FileName = logDirectory, UseShellExecute = true });
    }

    private void CopyDiagnosticsButton_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        var builder = new StringBuilder()
            .AppendLine($"MorpheX Live {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}")
            .AppendLine($"Windows: {Environment.OSVersion.VersionString}")
            .AppendLine($"Displays: {app.MonitorService.Monitors.Count}")
            .AppendLine($"Library wallpapers: {app.LibraryService.Wallpapers.Count}")
            .AppendLine($"Collections: {app.LibraryService.Collections.Count}")
            .AppendLine($"Manual pause: {app.PlaybackService.IsManuallyPaused}")
            .AppendLine($"Active wallpapers: {app.WallpaperService.GetAllActiveWallpapers().Count}");
        Clipboard.SetText(builder.ToString());
        ModernDialogWindow.Success(
            title:   "Diagnostics",
            heading: "Copied to clipboard",
            message: "Diagnostics information has been copied to the clipboard.");
    }
    #endregion

    #region Updates
    private UpdateInfo? _pendingUpdate;

    private async void CheckUpdatesBtn_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        CheckUpdatesBtn.IsEnabled = false;
        CheckUpdatesBtn.Content = "Checking for updates…";
        InstallUpdateBtn.IsEnabled = false;

        try
        {
            var update = await app.UpdateService.CheckForUpdatesAsync();
            if (update != null)
            {
                ShowUpdateCard(update);
            }
            else
            {
                ShowUpdateStatus("MorpheX Live is up to date", $"Last checked today at {DateTime.Now:t}.");
            }
        }
        catch (Exception ex)
        {
            ShowUpdateStatus("Couldn’t check for updates", "Check your connection or try again later.");
            Log.Warning(ex, "Update check failed from Settings page");
        }
        finally
        {
            CheckUpdatesBtn.IsEnabled = true;
            CheckUpdatesBtn.Content = "Check for updates";
        }
    }

    private void ShowUpdateStatus(string title, string description, UpdateInfo? update = null)
    {
        _pendingUpdate = update;
        UpdateStatusCard.Visibility = Visibility.Visible;
        UpdateTitleText.Text = title;
        UpdateDescText.Text = description;
        InstallUpdateBtn.Visibility = update == null ? Visibility.Collapsed : Visibility.Visible;
        InstallUpdateBtn.IsEnabled = true;
        InstallUpdateBtn.Content = "Download and install";
        UpdateProgressPanel.Visibility = Visibility.Collapsed;
        UpdateStatusCard.BringIntoView();
    }

    internal void ShowUpdateCard(UpdateInfo update)
    {
        string size = update.FileSizeBytes > 0 ? $"  ·  {update.FormattedSize}" : "";
        ShowUpdateStatus("Update available",
            $"Version {update.Version}{size}\nMorpheX Live will close to install the update.", update);
    }

    private async void InstallUpdateBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_pendingUpdate == null) return;

        var app = (App)Application.Current;
        CheckUpdatesBtn.IsEnabled = false;
        InstallUpdateBtn.IsEnabled = false;
        InstallUpdateBtn.Content = "Downloading…";
        UpdateProgressPanel.Visibility = Visibility.Visible;
        UpdateProgressBar.Value = 0;
        UpdateProgressPercent.Text = "0%";
        UpdateProgressText.Text = "Downloading update";

        var progress = new Progress<double>(pct =>
        {
            UpdateProgressBar.Value = pct;
            UpdateProgressPercent.Text = $"{(int)pct}%";
        });

        try
        {
            string installerPath = await app.UpdateService.DownloadInstallerAsync(_pendingUpdate, progress);
            UpdateProgressText.Text = "Starting installation…";
            InstallUpdateBtn.Content = "Installing…";

            app.UpdateService.LaunchInstaller(installerPath, silent: true);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to download and execute update installer");
            UpdateProgressPanel.Visibility = Visibility.Collapsed;
            UpdateTitleText.Text = "Couldn’t install the update";
            UpdateDescText.Text = "Try again later. Your current version is still installed.";
            CheckUpdatesBtn.IsEnabled = true;
            InstallUpdateBtn.IsEnabled = true;
            InstallUpdateBtn.Content = "Try again";
        }
    }
    #endregion

}
