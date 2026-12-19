using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Application = System.Windows.Application;
using Panel = System.Windows.Controls.Panel;
using MorpheX.Core.Models;
using MorpheX.Core.Services;
using MorpheX.Core.Configuration;
using Serilog;

namespace MorpheX;

public sealed class DisplayViewModel
{
    public string DeviceId { get; set; } = string.Empty;
    public string ClearLabel { get; set; } = "Clear";
    public int ScalingIndex { get; set; }
    public bool ShowScaling { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public Visibility PrimaryVisibility { get; set; } = Visibility.Collapsed;
    public string SpecsString { get; set; } = string.Empty;
    public string ActiveWallpaperString { get; set; } = string.Empty;

    public bool HasAudioControls { get; set; }
    public bool IsMuted { get; set; }
    public bool IsNotMuted => !IsMuted;
    public int Volume { get; set; }
    public bool CustomVolume { get; set; }
    public string MuteTooltip => IsMuted ? "Unmute this display" : "Mute this display";

    // Per-monitor effects (0-200 range for sliders, maps to 0.0-2.0f)
    public int BrightnessValue { get; set; } = 100;
    public int ContrastValue { get; set; } = 100;
    public int SaturationValue { get; set; } = 100;
    public int ColorTempValue { get; set; } = 0;
    public string BrightnessText => $"{BrightnessValue}%";
    public string ContrastText => $"{ContrastValue}%";
    public string SaturationText => $"{SaturationValue}%";
    public string ColorTempText => ColorTempValue == 0 ? "Neutral" : (ColorTempValue > 0 ? $"+{ColorTempValue} Warm" : $"{ColorTempValue} Cool");
    public bool HasEffectsOverride { get; set; }
}

public partial class DisplaysPage : Page
{
    // Guard against recursive slider-change events during load
    private bool _loadingEffects;

    // Tracks which monitors have already shown the OLED brightness warning this session.
    // Clears for a monitor when brightness goes back below 170%, so warning fires again
    // if they exceed it a second time.
    private readonly HashSet<string> _oledWarned = new();

    public DisplaysPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += (_, _) => ((App)Application.Current).WallpaperService.AudioEnabledChanged -= SyncAudio;
    }

    private void SyncAudio(object? sender, EventArgs e) => RefreshDisplays();

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ((App)Application.Current).WallpaperService.AudioEnabledChanged += SyncAudio;
        RefreshDisplays();
    }

    private void UpdateScalingModeUI()
    {
        var app = (App)Application.Current;
        var settings = app.SettingsService.Settings;
        var targets = DisplaysList.ItemsSource.Cast<DisplayViewModel>().ToArray();
        var modes = targets.Select(t => settings.MonitorAssignments.GetValueOrDefault(t.DeviceId)?.ScalingMode
            ?? settings.Display.DefaultScalingMode).Distinct().ToArray();
        var mode = modes.FirstOrDefault(settings.Display.DefaultScalingMode);
        ScalingHint.Text = targets.Length > 1
            ? "Choose here to replace scaling on all displays. Adjust individual screens below."
            : "Choose how the wallpaper fits your desktop.";
        var accentBrush = (System.Windows.Media.Brush)FindResource("MxAccentBrush");
        var subtleAccentBrush = (System.Windows.Media.Brush)FindResource("MxAccentSubtleBrush");
        var defaultBorderBrush = (System.Windows.Media.Brush)FindResource("CardStrokeColorDefaultBrush");
        var defaultBgBrush = (System.Windows.Media.Brush)FindResource("CardBackgroundFillColorDefaultBrush");

        ScalingCropCard.BorderBrush = defaultBorderBrush;
        ScalingCropCard.Background = defaultBgBrush;
        ScalingFitCard.BorderBrush = defaultBorderBrush;
        ScalingFitCard.Background = defaultBgBrush;
        ScalingStretchCard.BorderBrush = defaultBorderBrush;
        ScalingStretchCard.Background = defaultBgBrush;

        if (modes.Length > 1)
        {
            ActiveScalingBadgeText.Text = "Mixed";
            return;
        }
        switch (mode)
        {
            case ScalingMode.Fit:
                ScalingFitCard.BorderBrush = accentBrush;
                ScalingFitCard.Background = subtleAccentBrush;
                ActiveScalingBadgeText.Text = "Fit";
                break;
            case ScalingMode.Stretch:
                ScalingStretchCard.BorderBrush = accentBrush;
                ScalingStretchCard.Background = subtleAccentBrush;
                ActiveScalingBadgeText.Text = "Stretch";
                break;
            case ScalingMode.Fill:
            default:
                ScalingCropCard.BorderBrush = accentBrush;
                ScalingCropCard.Background = subtleAccentBrush;
                ActiveScalingBadgeText.Text = "Crop to fill";
                break;
        }
    }

    private void Mode_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is not (System.Windows.Input.Key.Enter or System.Windows.Input.Key.Space) || e.IsRepeat) return;
        e.Handled = true;
        if (sender is FrameworkElement { Tag: "PerDisplay" or "Duplicate" or "Span" })
            PlacementMode_Click(sender, e);
        else ScalingMode_Click(sender, e);
    }

    private void ScalingMode_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement card && card.Tag is string modeStr)
        {
            var app = (App)Application.Current;
            var mode = modeStr switch
            {
                "Fit" => ScalingMode.Fit,
                "Stretch" => ScalingMode.Stretch,
                _ => ScalingMode.Fill
            };

            Log.Information("User switched default video scaling mode to: {Mode}", mode);

            // Re-apply scaling to all active wallpapers live without reload
            app.WallpaperService.ApplyScalingToAll(mode);
            RefreshDisplays();
        }
    }

    private void UpdatePlacementModeUI(string mode)
    {
        var accentBrush = (System.Windows.Media.Brush)FindResource("MxAccentBrush");
        var subtleAccentBrush = (System.Windows.Media.Brush)FindResource("MxAccentSubtleBrush");
        var defaultBorderBrush = (System.Windows.Media.Brush)FindResource("CardStrokeColorDefaultBrush");
        var defaultBgBrush = (System.Windows.Media.Brush)FindResource("CardBackgroundFillColorDefaultBrush");

        ModePerDisplayCard.BorderBrush = defaultBorderBrush;
        ModePerDisplayCard.Background = defaultBgBrush;
        ModeDuplicateCard.BorderBrush = defaultBorderBrush;
        ModeDuplicateCard.Background = defaultBgBrush;
        ModeSpanCard.BorderBrush = defaultBorderBrush;
        ModeSpanCard.Background = defaultBgBrush;

        if (string.Equals(mode, "Duplicate", StringComparison.OrdinalIgnoreCase))
        {
            ModeDuplicateCard.BorderBrush = accentBrush;
            ModeDuplicateCard.Background = subtleAccentBrush;
            ActiveModeBadgeText.Text = "Mirror";
        }
        else if (string.Equals(mode, "Span", StringComparison.OrdinalIgnoreCase))
        {
            ModeSpanCard.BorderBrush = accentBrush;
            ModeSpanCard.Background = subtleAccentBrush;
            ActiveModeBadgeText.Text = "Span";
        }
        else
        {
            ModePerDisplayCard.BorderBrush = accentBrush;
            ModePerDisplayCard.Background = subtleAccentBrush;
            ActiveModeBadgeText.Text = "Per display";
        }
    }

    private bool _switching;

    private async void PlacementMode_Click(object sender, RoutedEventArgs e)
    {
        if (_switching || sender is not FrameworkElement { Tag: string mode }) return;
        var app = (App)Application.Current;
        var service = app.WallpaperService;
        var settings = app.SettingsService.Settings;
        var previous = settings.Display.PlacementMode;
        if (previous == mode) return;
        _switching = true;
        try
        {
            var primary = app.MonitorService.Monitors.FirstOrDefault(m => m.IsPrimary);
            var active = (primary == null ? null : service.GetActiveWallpaper(primary.DeviceId))
                ?? service.GetAllActiveWallpapers().FirstOrDefault();
            settings.Display.PlacementMode = mode;
            if (mode == "PerDisplay")
            {
                if (previous == "Span")
                {
                    await service.RemoveWallpaperAsync(WallpaperService.SpanDeviceId);
                    await app.RestoreWallpapersAsync();
                    if (primary != null && active != null && service.GetActiveWallpaper(primary.DeviceId) == null)
                        await service.SetWallpaperAsync(primary.DeviceId, active);
                }
            }
            else if (active != null)
                await service.SetWallpaperOnAllMonitorsAsync(active);
            else if (mode == "Duplicate")
                settings.Display.MirroredWallpaperId = "";
            else if (mode == "Span")
                settings.MonitorAssignments[WallpaperService.SpanDeviceId] = new MonitorAssignment();
            service.ReapplyAudio();
            app.PlaybackService?.PollNow();
            await app.SettingsService.SaveAsync();
        }
        catch (Exception ex)
        {
            settings.Display.PlacementMode = previous;
            Log.Error(ex, "Unable to switch wallpaper placement");
            Views.ModernDialogWindow.Error("Displays", "Could not change placement", ex.Message);
        }
        finally
        {
            _switching = false;
            UpdatePlacementModeUI(settings.Display.PlacementMode);
            RefreshDisplays();
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        app.MonitorService.Refresh();
        RefreshDisplays();
    }

    private void IdentifyButton_Click(object sender, RoutedEventArgs e)
    {
        Log.Information("Identify displays clicked");
        DisplayIdentifyHelper.ShowIdentifyOverlays();
    }

    public void RefreshDisplays()
    {
        _loadingEffects = true;
        var app = (App)Application.Current;
        UpdatePlacementModeUI(app.SettingsService.Settings.Display.PlacementMode);
        var monitors = app.MonitorService.Monitors;

        DisplaysCountText.Text = $"{monitors.Count} display{(monitors.Count != 1 ? "s" : "")} detected";

        // A span has just one playback, audio and effects target.
        if (monitors.Count > 0 && app.SettingsService.Settings.Display.PlacementMode == "Span")
            monitors = [new MonitorInfo { DeviceId = WallpaperService.SpanDeviceId, DisplayName = "All displays",
                Bounds = DisplayLayout.SpanBounds(monitors) }];

        var audio = app.SettingsService.Settings.Audio;
        bool showAudio = false;
        var list = new List<DisplayViewModel>();
        foreach (var m in monitors)
        {
            var active = app.WallpaperService.GetActiveWallpaper(m.DeviceId);
            bool hasAudio = active != null && active.Type is WallpaperType.Video or WallpaperType.Scene;
            showAudio |= hasAudio;
            bool isMuted = app.WallpaperService.IsMonitorMuted(m.DeviceId);
            int volume = app.WallpaperService.GetMonitorVolume(m.DeviceId);

            // Load per-monitor effects
            app.SettingsService.Settings.MonitorAssignments.TryGetValue(m.DeviceId, out var assignment);
            var fx = assignment?.Effects;
            var global = app.SettingsService.Settings.Effects;

            int brightness = (int)Math.Round((fx?.Brightness ?? global.Brightness) * 100f);
            if (brightness > 170)
            {
                _oledWarned.Add(m.DeviceId);
            }

            list.Add(new DisplayViewModel
            {
                DeviceId = m.DeviceId,
                ClearLabel = app.SettingsService.Settings.Display.PlacementMode == "Duplicate" ? "Clear all" : "Clear",
                ScalingIndex = (int)(assignment?.ScalingMode ?? app.SettingsService.Settings.Display.DefaultScalingMode),
                ShowScaling = monitors.Count > 1,
                DisplayName = m.DisplayName,
                PrimaryVisibility = m.IsPrimary ? Visibility.Visible : Visibility.Collapsed,
                SpecsString = m.DeviceId == WallpaperService.SpanDeviceId
                    ? $"{m.Bounds.Width} × {m.Bounds.Height}  ·  Shared audio and effects"
                    : $"{m.Bounds.Width} × {m.Bounds.Height}  ·  {m.RefreshRate} Hz  ·  {m.DpiScale:P0}",
                ActiveWallpaperString = active?.Name ?? "No wallpaper",
                HasAudioControls = hasAudio && audio.Enabled,
                CustomVolume = assignment?.Volume.HasValue == true,
                IsMuted = isMuted,
                Volume = volume,
                BrightnessValue  = brightness,
                ContrastValue    = (int)Math.Round((fx?.Contrast     ?? global.Contrast)     * 100f),
                SaturationValue  = (int)Math.Round((fx?.Saturation   ?? global.Saturation)   * 100f),
                ColorTempValue   = fx?.ColorTemperature ?? global.ColorTemperature,
                HasEffectsOverride = fx?.HasAnyOverride == true,
            });
        }

        DisplayAudio.IsChecked = audio.Enabled;
        DisplayAudio.Visibility = AudioHint.Visibility = showAudio ? Visibility.Visible : Visibility.Collapsed;
        AudioHint.Text = !audio.Enabled ? "Sound is off for all displays. Your individual volume and mute settings are kept."
            : app.SettingsService.Settings.Display.PlacementMode == "Duplicate"
                ? "Mirrored wallpapers play sound on the primary display by default. Unmute another display to hear it there too."
                : $"Default volume is {audio.Volume}%. Change it in Effects or adjust the sliders below.";
        DisplaysList.ItemsSource = list;
        UpdateScalingModeUI();
        _loadingEffects = false;
    }

    private void DisplayScaling_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingEffects || sender is not System.Windows.Controls.ComboBox { IsLoaded: true, Tag: string id } box ||
            box.SelectedIndex is < 0 or > 2) return;
        var app = (App)Application.Current;
        app.WallpaperService.ApplyScalingToMonitor(id, (ScalingMode)box.SelectedIndex);
        UpdateScalingModeUI();
    }

    private async void DisplayAudio_Click(object sender, RoutedEventArgs e)
    {
        await ((App)Application.Current).WallpaperService.SetAudioEnabledAsync(DisplayAudio.IsChecked == true);
    }

    private void DefaultVolume_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string id }) return;
        ((App)Application.Current).WallpaperService.SetMonitorVolume(id, null);
        RefreshDisplays();
    }

    private void MuteToggle_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is string deviceId)
        {
            var app = (App)Application.Current;
            bool currentMuted = app.WallpaperService.IsMonitorMuted(deviceId);
            app.WallpaperService.SetMonitorMuted(deviceId, !currentMuted);
            app.PlaybackService?.PollNow();
            RefreshDisplays();
        }
    }

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (sender is FrameworkElement element && element.Tag is string deviceId)
        {
            var app = (App)Application.Current;
            if (_loadingEffects || !element.IsLoaded) return;
            int newVolume = (int)Math.Round(e.NewValue);
            app.WallpaperService.SetMonitorVolume(deviceId, newVolume);

            if (element.FindName("RestoreVolume") is FrameworkElement reset)
                reset.IsEnabled = true;
        }
    }

    private async void ClearWallpaper_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is string deviceId)
        {
            var app = (App)Application.Current;
            try
            {
                var settings = app.SettingsService.Settings;
                bool mirror = settings.Display.PlacementMode == "Duplicate";
                if (mirror) settings.Display.MirroredWallpaperId = "";
                var targets = mirror ? app.MonitorService.Monitors.Select(m => m.DeviceId).ToArray() : [deviceId];
                foreach (var target in targets)
                {
                    await app.WallpaperService.RemoveWallpaperAsync(target);
                    if (settings.MonitorAssignments.TryGetValue(target, out var assignment))
                    {
                        assignment.WallpaperId = null;
                        assignment.SavedPositionSeconds = 0;
                    }
                }
                await app.SettingsService.SaveAsync();
                RefreshDisplays();
                Log.Information("Cleared wallpaper for display {DeviceId}", deviceId);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to clear wallpaper for display {DeviceId}", deviceId);
            }
        }
    }

    // ── Per-Monitor Effects ──────────────────────────────────────────────────

    private MonitorEffectsSettings GetOrCreateMonitorEffects(string deviceId)
    {
        var app = (App)Application.Current;
        var assignments = app.SettingsService.Settings.MonitorAssignments;
        if (!assignments.TryGetValue(deviceId, out var assignment))
        {
            assignment = new MonitorAssignment();
            assignments[deviceId] = assignment;
        }
        assignment.Effects ??= new MonitorEffectsSettings();
        return assignment.Effects;
    }

    private void BrightnessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loadingEffects || sender is not FrameworkElement { IsLoaded: true }) return;
        if (sender is FrameworkElement element && element.Tag is string deviceId)
        {
            int val = (int)Math.Round(e.NewValue);

            if (val > 170)
            {
                // Only warn once per crossing — reset when they go back below 170
                if (_oledWarned.Add(deviceId))
                {
                    Views.ModernDialogWindow.Warning(
                        "High Brightness Warning",
                        "Brightness above 170% may accelerate OLED display wear",
                        "Consider keeping brightness at or below 170% for OLED/AMOLED screens to reduce panel stress.");
                }
            }
            else
            {
                // Reset so warning fires again next time they cross the threshold
                _oledWarned.Remove(deviceId);
            }

            var fx = GetOrCreateMonitorEffects(deviceId);
            fx.Brightness = Math.Clamp(val / 100f, 0.05f, 2.0f);
            ApplyAndSaveMonitor(deviceId);
            UpdateEffectLabel(element, $"{val}%");
        }
    }

    private void ContrastSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loadingEffects || sender is not FrameworkElement { IsLoaded: true }) return;
        if (sender is FrameworkElement element && element.Tag is string deviceId)
        {
            int val = (int)Math.Round(e.NewValue);
            var fx = GetOrCreateMonitorEffects(deviceId);
            fx.Contrast = Math.Clamp(val / 100f, 0.05f, 2.5f);
            ApplyAndSaveMonitor(deviceId);
            UpdateEffectLabel(element, $"{val}%");
        }
    }

    private void SaturationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loadingEffects || sender is not FrameworkElement { IsLoaded: true }) return;
        if (sender is FrameworkElement element && element.Tag is string deviceId)
        {
            int val = (int)Math.Round(e.NewValue);
            var fx = GetOrCreateMonitorEffects(deviceId);
            fx.Saturation = Math.Clamp(val / 100f, 0.0f, 3.0f);
            ApplyAndSaveMonitor(deviceId);
            UpdateEffectLabel(element, $"{val}%");
        }
    }

    private void ColorTempSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loadingEffects || sender is not FrameworkElement { IsLoaded: true }) return;
        if (sender is FrameworkElement element && element.Tag is string deviceId)
        {
            int val = (int)Math.Round(e.NewValue);
            var fx = GetOrCreateMonitorEffects(deviceId);
            fx.ColorTemperature = Math.Clamp(val, -50, 50);
            ApplyAndSaveMonitor(deviceId);
            string label = val == 0 ? "Neutral" : (val > 0 ? $"+{val} Warm" : $"{val} Cool");
            UpdateEffectLabel(element, label);
        }
    }

    private void ResetMonitorEffects_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is string deviceId)
        {
            var app = (App)Application.Current;
            if (app.SettingsService.Settings.MonitorAssignments.TryGetValue(deviceId, out var assignment))
            {
                assignment.Effects = null;
            }
            app.WallpaperService.ApplyEffectsToMonitor(deviceId);
            _ = app.SettingsService.SaveAsync();
            RefreshDisplays();
        }
    }

    private void ApplyAndSaveMonitor(string deviceId)
    {
        var app = (App)Application.Current;
        app.WallpaperService.ApplyEffectsToMonitor(deviceId);
        _ = app.SettingsService.SaveAsync();
    }

    private static void UpdateEffectLabel(FrameworkElement slider, string text)
    {
        // Walk up to find sibling TextBlock in parent StackPanel
        if (slider.Parent is Panel panel)
        {
            var tb = panel.Children.OfType<TextBlock>().LastOrDefault();
            if (tb != null) tb.Text = text;
        }
    }
}
