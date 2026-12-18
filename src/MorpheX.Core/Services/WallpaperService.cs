using MorpheX.Core.Desktop;
using MorpheX.Core.Models;
using MorpheX.Core.Providers;
using Serilog;

namespace MorpheX.Core.Services;

public interface IWallpaperService : IDisposable
{
    bool Initialize();

    const string SpanDeviceId = "SPAN";

    Task SetWallpaperAsync(string monitorDeviceId, WallpaperInfo wallpaper,
                            CancellationToken ct = default, bool skipSave = false);

    Task SetSpannedWallpaperAsync(WallpaperInfo wallpaper, CancellationToken ct = default, bool skipSave = false);

    Task SetWallpaperOnAllMonitorsAsync(WallpaperInfo wallpaper, CancellationToken ct = default);

    void ApplyScalingToMonitor(string monitorDeviceId, ScalingMode mode);

    void ApplyScalingToAll(ScalingMode mode);

    Task RemoveWallpaperAsync(string monitorDeviceId);

    void PauseAll();

    void ResumeAll();

    void PauseMonitor(string monitorDeviceId);

    void ResumeMonitor(string monitorDeviceId);

    void UnloadMonitorResources(string monitorDeviceId);

    void SetVolume(float volume);

    void SetMonitorVolume(string monitorDeviceId, int volume);

    void SetMonitorMuted(string monitorDeviceId, bool muted);

    int GetMonitorVolume(string monitorDeviceId);

    bool IsMonitorMuted(string monitorDeviceId);

    bool IsAnyPlaying { get; }
    bool IsPlaying(string deviceId);

    bool IsWallpaperActive(string wallpaperId);

    IReadOnlyList<WallpaperInfo> GetAllActiveWallpapers();

    WallpaperInfo? GetActiveWallpaper(string monitorDeviceId);

    Task HandleMonitorChangeAsync();

    Task RecoverFromExplorerRestartAsync();

    Task ReloadActiveWallpapersAsync();

    /// <summary>Apply brightness/contrast/saturation/colorTemp effects to all active wallpapers.
    /// Each monitor uses its own Effects override if set, otherwise falls back to global Effects.</summary>
    void ApplyEffectsToAll(float brightnessOverride = -1f);

    /// <summary>Apply effects to a single monitor (used by per-monitor effects UI).</summary>
    void ApplyEffectsToMonitor(string monitorDeviceId);

    /// <summary>Set playback speed on all active video wallpapers.</summary>
    void SetPlaybackRate(float rate);

    /// <summary>Pick a random wallpaper from the library and set it on the given monitor.</summary>
    Task SetRandomWallpaperAsync(string monitorDeviceId);
}

public sealed class WallpaperService : IWallpaperService
{
    public const string SpanDeviceId = IWallpaperService.SpanDeviceId;
    private readonly WorkerWInterop _workerW = new();
    private readonly IMonitorService _monitorService;
    private readonly ISettingsService _settingsService;
    private readonly WallpaperProviderFactory _providerFactory;
    private readonly ILibraryService? _libraryService;

    private readonly Dictionary<string, MonitorWallpaperState> _monitorStates = new();

    private bool _disposed;

    public bool IsAnyPlaying => _monitorStates.Values.Any(s => s.Provider?.State == WallpaperState.Playing);
    public bool IsPlaying(string deviceId) =>
        _monitorStates.TryGetValue(deviceId, out var state) && state.Provider?.State == WallpaperState.Playing;

    public WallpaperService(IMonitorService monitorService, ISettingsService settingsService,
                             WallpaperProviderFactory providerFactory, ILibraryService? libraryService = null)
    {
        _monitorService = monitorService;
        _settingsService = settingsService;
        _providerFactory = providerFactory;
        _libraryService = libraryService;
    }

    public bool Initialize()
    {
        if (!_workerW.Initialize())
        {
            Log.Error("Failed to initialize WorkerW desktop integration");
            return false;
        }

        Log.Information("WallpaperService initialized successfully");
        return true;
    }

    public async Task SetWallpaperAsync(string monitorDeviceId, WallpaperInfo wallpaper,
                                         CancellationToken ct = default, bool skipSave = false)
    {
        // Reload, resume and Explorer recovery also pass the shared span target.
        if (monitorDeviceId == SpanDeviceId)
        {
            await SetSpannedWallpaperAsync(wallpaper, ct, skipSave);
            return;
        }
        var monitor = _monitorService.Monitors.FirstOrDefault(m => m.DeviceId == monitorDeviceId);
        if (monitor == null)
        {
            Log.Warning("Cannot set wallpaper: monitor {DeviceId} not found", monitorDeviceId);
            return;
        }        
        var filePath = wallpaper.EffectivePath;
        bool exists = wallpaper.Type == WallpaperType.Scene
            ? (Directory.Exists(filePath) || File.Exists(filePath))
            : File.Exists(filePath);
        if (!exists)
        {
            var msg = $"Wallpaper file not found on disk:\n{filePath}\n\nIt may have been moved, renamed, or deleted.";
            Log.Error("Wallpaper file not found: {Path}", filePath);
            throw new FileNotFoundException(msg, filePath);
        }

        if (_monitorStates.ContainsKey(SpanDeviceId))
        {
            await RemoveWallpaperAsync(SpanDeviceId);
        }

        await RemoveWallpaperAsync(monitorDeviceId);

        if (!_workerW.IsAttached)
        {
            Log.Information("WorkerW not attached, attempting to initialize...");
            _workerW.Initialize();
        }

        var host = new WallpaperHostWindow();

        bool isLayered = wallpaper.Type is WallpaperType.Image or WallpaperType.AnimatedImage or WallpaperType.Scene;
        if (!host.Create(_workerW.WorkerWHandle,
            monitor.Bounds.X, monitor.Bounds.Y,
            monitor.Bounds.Width, monitor.Bounds.Height,
            isLayered))
        {
            Log.Error("Failed to create wallpaper host window on monitor {DeviceId}", monitorDeviceId);
            host.Dispose();
            return;
        }

        IWallpaperProvider provider;
        try
        {
            provider = _providerFactory.Create(wallpaper.Type);
        }
        catch (NotSupportedException ex)
        {
            Log.Error(ex, "No provider for wallpaper type {Type}", wallpaper.Type);
            host.Dispose();
            return;
        }

        var scaling = _settingsService.Settings.Display.DefaultScalingMode;
        var assignment = _settingsService.Settings.MonitorAssignments
            .GetValueOrDefault(monitorDeviceId);
        if (assignment?.ScalingMode.HasValue == true)
        {
            scaling = assignment.ScalingMode.Value;
        }

        if (provider is VideoWallpaperProvider vwp)
            ConfigurePlayer(vwp, monitorDeviceId);

        try
        {
            await provider.LoadAsync(wallpaper, host.Handle,
                monitor.Bounds.Width, monitor.Bounds.Height,
                scaling, ct);

            ApplyAudioToMonitor(monitorDeviceId, provider);

            Log.Information("Wallpaper '{Name}' ({Type}) set on monitor {DeviceId}",
                wallpaper.Name, wallpaper.Type, monitorDeviceId);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load wallpaper '{Name}' on monitor {DeviceId}",
                wallpaper.Name, monitorDeviceId);
            provider.Dispose();
            host.Dispose();
            return;
        }

        _monitorStates[monitorDeviceId] = new MonitorWallpaperState
        {
            MonitorDeviceId = monitorDeviceId,
            Wallpaper = wallpaper,
            Host = host,
            Provider = provider
        };

        if (!_settingsService.Settings.MonitorAssignments.TryGetValue(monitorDeviceId, out var savedAssignment))
        {
            savedAssignment = new Configuration.MonitorAssignment();
            _settingsService.Settings.MonitorAssignments[monitorDeviceId] = savedAssignment;
        }
        savedAssignment.WallpaperId = wallpaper.Id;
        savedAssignment.ScalingMode = scaling;
        if (!skipSave)
        {
            await _settingsService.SaveAsync(ct);
        }

        // Apply effects and playback rate after successful load
        ApplyEffectsToMonitor(monitorDeviceId);
        if (provider is VideoWallpaperProvider loaded_vwp)
            loaded_vwp.SetPlaybackRate(_settingsService.Settings.Playback.PlaybackRate);

        Utilities.MemoryOptimizer.TrimWorkingSet();
    }

    public IEnumerable<(string DeviceId, string WallpaperId)> RestoreTargets() =>
        DisplayLayout.RestoreTargets(_monitorService.Monitors, _settingsService.Settings);

    public async Task ClearActiveWallpapersAsync()
    {
        foreach (var deviceId in _monitorStates.Keys.ToArray())
            await RemoveWallpaperAsync(deviceId);
    }

    public async Task RemoveWallpaperAsync(string monitorDeviceId)
    {
        if (_monitorStates.TryGetValue(monitorDeviceId, out var state))
        {
            try
            {
                if (state.Provider != null)
                {
                    await state.Provider.UnloadAsync();
                    state.Provider.Dispose();
                }
                state.Host?.Dispose();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Error during wallpaper cleanup on monitor {DeviceId}", monitorDeviceId);
            }

            _monitorStates.Remove(monitorDeviceId);
            Log.Information("Removed wallpaper from monitor {DeviceId}", monitorDeviceId);
            Utilities.MemoryOptimizer.TrimWorkingSet();
        }
    }

    public void PauseAll()
    {
        foreach (var state in _monitorStates.Values)
        {
            if (state.Provider != null && _settingsService.Settings.Playback.ResumeFromPreviousPosition)
            {
                SaveProviderPosition(state.MonitorDeviceId, state.Provider);
            }
            state.Provider?.Pause();
        }
        Log.Debug("Paused all wallpapers");
    }

    public void ResumeAll()
    {
        foreach (var deviceId in _monitorStates.Keys.ToArray()) ResumeMonitor(deviceId);
        Log.Debug("Resumed all wallpapers");
    }

    public void PauseMonitor(string monitorDeviceId)
    {
        if (_monitorStates.TryGetValue(monitorDeviceId, out var state))
        {
            if (state.Provider != null && _settingsService.Settings.Playback.ResumeFromPreviousPosition)
            {
                SaveProviderPosition(monitorDeviceId, state.Provider);
            }
            state.Provider?.Pause();
        }
    }

    public void ResumeMonitor(string monitorDeviceId)
    {
        if (_monitorStates.TryGetValue(monitorDeviceId, out var state))
        {
            if (state.Provider == null) return;
            if (state.Provider is VideoWallpaperProvider video && video.State == WallpaperState.Unloaded)
            {
                _ = ResumeUnloadedAsync(state, video);
                return;
            }

            if (!_settingsService.Settings.Playback.ResumeFromPreviousPosition)
            {
                state.Provider.SetResumePosition(TimeSpan.Zero);
            }
            state.Provider.Resume();
        }
    }

    private async Task ResumeUnloadedAsync(MonitorWallpaperState state, VideoWallpaperProvider video)
    {
        if (state.Host is not { IsCreated: true } host) return;
        var playback = _settingsService.Settings.Playback;
        if (!playback.ResumeFromPreviousPosition) video.SetResumePosition(TimeSpan.Zero);
        ConfigurePlayer(video, state.MonitorDeviceId);
        try
        {
            // Keep the original HWND, placement and display scaling across decoder lifetimes.
            NativeMethods.ShowWindow(host.Handle, 4); // SW_SHOWNOACTIVATE
            await video.ReloadAsync(state.Wallpaper, host.Handle);
            if (_monitorStates.GetValueOrDefault(state.MonitorDeviceId) != state) return;
            ApplyAudioToMonitor(state.MonitorDeviceId, video);
            video.SetPlaybackRate(playback.PlaybackRate);
            ApplyEffectsToMonitor(state.MonitorDeviceId);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to resume video on {DeviceId}", state.MonitorDeviceId);
        }
    }

    public void UnloadMonitorResources(string monitorDeviceId)
    {
        if (!_monitorStates.TryGetValue(monitorDeviceId, out var state) ||
            state.Provider is not VideoWallpaperProvider { State: WallpaperState.Paused } video) return;
        SaveProviderPosition(monitorDeviceId, video);
        if (state.Host is { IsCreated: true } host)
            NativeMethods.ShowWindow(host.Handle, NativeMethods.SW_HIDE);
        video.UnloadAsync().GetAwaiter().GetResult();
    }

    public async Task SetWallpaperOnAllMonitorsAsync(WallpaperInfo wallpaper, CancellationToken ct = default)
    {
        var display = _settingsService.Settings.Display;
        if (display.PlacementMode.Equals("Span", StringComparison.OrdinalIgnoreCase))
        {
            await SetSpannedWallpaperAsync(wallpaper, ct);
            return;
        }
        foreach (var monitor in _monitorService.Monitors)
        {
            await SetWallpaperAsync(monitor.DeviceId, wallpaper, ct, skipSave: true);
        }
        if (display.PlacementMode.Equals("Duplicate", StringComparison.OrdinalIgnoreCase))
            display.MirroredWallpaperId = wallpaper.Id;
        await _settingsService.SaveAsync(ct);
    }

    public async Task SetSpannedWallpaperAsync(WallpaperInfo wallpaper,
                                               CancellationToken ct = default, bool skipSave = false)
    {
        var monitors = _monitorService.Monitors;
        if (monitors.Count == 0)
        {
            Log.Warning("Cannot set spanned wallpaper: No monitors found");
            return;
        }

        var filePath = wallpaper.EffectivePath;
        bool exists = wallpaper.Type == WallpaperType.Scene
            ? (Directory.Exists(filePath) || File.Exists(filePath))
            : File.Exists(filePath);
        if (!exists)
        {
            var msg = $"Wallpaper file not found on disk:\n{filePath}\n\nIt may have been moved, renamed, or deleted.";
            Log.Error("Wallpaper file not found: {Path}", filePath);
            throw new FileNotFoundException(msg, filePath);
        }

        // Clean up any existing wallpapers across all monitors
        await ClearActiveWallpapersAsync();

        if (!_workerW.IsAttached)
        {
            Log.Information("WorkerW not attached, attempting to initialize...");
            _workerW.Initialize();
        }

        var bounds = DisplayLayout.SpanBounds(monitors);
        int minX = bounds.X, minY = bounds.Y, spanWidth = bounds.Width, spanHeight = bounds.Height;

        var host = new WallpaperHostWindow();
        bool isLayered = wallpaper.Type is WallpaperType.Image or WallpaperType.AnimatedImage or WallpaperType.Scene;
        if (!host.Create(_workerW.WorkerWHandle, minX, minY, spanWidth, spanHeight, isLayered))
        {
            Log.Error("Failed to create wallpaper host window for span display ({W}x{H})", spanWidth, spanHeight);
            host.Dispose();
            return;
        }

        IWallpaperProvider provider;
        try
        {
            provider = _providerFactory.Create(wallpaper.Type);
        }
        catch (NotSupportedException ex)
        {
            Log.Error(ex, "No provider for wallpaper type {Type}", wallpaper.Type);
            host.Dispose();
            return;
        }

        var scaling = _settingsService.Settings.Display.DefaultScalingMode;
        if (_settingsService.Settings.MonitorAssignments.TryGetValue(SpanDeviceId, out var assign) && assign.ScalingMode.HasValue)
        {
            scaling = assign.ScalingMode.Value;
        }

        if (provider is VideoWallpaperProvider vwp)
            ConfigurePlayer(vwp, SpanDeviceId);

        try
        {
            await provider.LoadAsync(wallpaper, host.Handle, spanWidth, spanHeight, scaling, ct);
            ApplyAudioToMonitor(SpanDeviceId, provider);
            Log.Information("Spanned wallpaper '{Name}' ({Type}) set across {Count} monitors ({W}x{H})",
                wallpaper.Name, wallpaper.Type, monitors.Count, spanWidth, spanHeight);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to load spanned wallpaper '{Name}'", wallpaper.Name);
            provider.Dispose();
            host.Dispose();
            return;
        }

        _monitorStates[SpanDeviceId] = new MonitorWallpaperState
        {
            MonitorDeviceId = SpanDeviceId,
            Wallpaper = wallpaper,
            Host = host,
            Provider = provider
        };

        _settingsService.Settings.Display.PlacementMode = "Span";
        if (!_settingsService.Settings.MonitorAssignments.TryGetValue(SpanDeviceId, out var savedAssign))
        {
            savedAssign = new Configuration.MonitorAssignment();
            _settingsService.Settings.MonitorAssignments[SpanDeviceId] = savedAssign;
        }
        savedAssign.WallpaperId = wallpaper.Id;
        savedAssign.ScalingMode = scaling;

        if (!skipSave)
        {
            await _settingsService.SaveAsync(ct);
        }

        ApplyEffectsToMonitor(SpanDeviceId);
        if (provider is VideoWallpaperProvider loadedVwp)
            loadedVwp.SetPlaybackRate(_settingsService.Settings.Playback.PlaybackRate);

        Utilities.MemoryOptimizer.TrimWorkingSet();
    }

    public void ApplyScalingToMonitor(string monitorDeviceId, ScalingMode mode)
    {
        if (!_settingsService.Settings.MonitorAssignments.TryGetValue(monitorDeviceId, out var assign))
        {
            assign = new Configuration.MonitorAssignment();
            _settingsService.Settings.MonitorAssignments[monitorDeviceId] = assign;
        }
        assign.ScalingMode = mode;
        _ = _settingsService.SaveAsync();
        UpdateScaling(monitorDeviceId, mode);
    }

    private void UpdateScaling(string monitorDeviceId, ScalingMode mode)
    {
        if (_monitorStates.TryGetValue(monitorDeviceId, out var state) && state.Provider != null)
        {
            int w, h;
            if (monitorDeviceId == SpanDeviceId)
            {
                var span = DisplayLayout.SpanBounds(_monitorService.Monitors);
                if (span.IsEmpty) return;
                w = span.Width;
                h = span.Height;
            }
            else
            {
                var mon = _monitorService.Monitors.FirstOrDefault(m => m.DeviceId == monitorDeviceId);
                w = mon?.Bounds.Width ?? 1920;
                h = mon?.Bounds.Height ?? 1080;
            }
            state.Provider.ApplyScaling(mode, w, h);
            Log.Information("Applied scaling {Mode} to monitor {DeviceId}", mode, monitorDeviceId);
        }
    }

    public void ApplyScalingToAll(ScalingMode mode)
    {
        _settingsService.Settings.Display.DefaultScalingMode = mode;
        // Include dormant assignments so switching between Span and Mirror cannot
        // resurrect a previous scaling mode. Write the settings file just once.
        foreach (var saved in _settingsService.Settings.MonitorAssignments.Values)
            saved.ScalingMode = mode;
        foreach (var deviceId in _monitorStates.Keys.ToList())
        {
            UpdateScaling(deviceId, mode);
        }
        _ = _settingsService.SaveAsync();
    }

    /// <inheritdoc />
    public void ApplyEffectsToAll(float brightnessOverride = -1f)
    {
        var globalEffects = _settingsService.Settings.Effects;
        foreach (var (deviceId, state) in _monitorStates)
        {
            if (state.Provider == null) continue;

            var monitorEffects = _settingsService.Settings.MonitorAssignments
                .GetValueOrDefault(deviceId)?.Effects;

            if (monitorEffects != null && monitorEffects.HasAnyOverride)
            {
                var (b, c, s, t) = monitorEffects.Resolve(globalEffects);
                var effectiveEffects = new Configuration.WallpaperEffectsSettings
                {
                    Brightness = brightnessOverride >= 0 ? brightnessOverride : b,
                    Contrast = c,
                    Saturation = s,
                    ColorTemperature = t
                };
                WallpaperEffectsService.Apply(state.Provider, effectiveEffects);
            }
            else
            {
                WallpaperEffectsService.Apply(state.Provider, globalEffects, brightnessOverride);
            }
        }
    }

    /// <inheritdoc />
    public void ApplyEffectsToMonitor(string monitorDeviceId)
    {
        if (!_monitorStates.TryGetValue(monitorDeviceId, out var state) || state.Provider == null)
            return;

        var globalEffects = _settingsService.Settings.Effects;
        var monitorEffects = _settingsService.Settings.MonitorAssignments
            .GetValueOrDefault(monitorDeviceId)?.Effects;

        if (monitorEffects != null && monitorEffects.HasAnyOverride)
        {
            var (b, c, s, t) = monitorEffects.Resolve(globalEffects);
            var effectiveEffects = new Configuration.WallpaperEffectsSettings
            {
                Brightness = b, Contrast = c, Saturation = s, ColorTemperature = t
            };
            WallpaperEffectsService.Apply(state.Provider, effectiveEffects);
        }
        else
        {
            WallpaperEffectsService.Apply(state.Provider, globalEffects);
        }
    }

    /// <inheritdoc />
    public void SetPlaybackRate(float rate)
    {
        foreach (var state in _monitorStates.Values)
        {
            if (state.Provider is VideoWallpaperProvider vwp)
                vwp.SetPlaybackRate(rate);
        }
    }

    /// <inheritdoc />
    public async Task SetRandomWallpaperAsync(string monitorDeviceId)
    {
        try
        {
            var allWallpapers = _libraryService?.Wallpapers ?? (IReadOnlyList<WallpaperInfo>)Array.Empty<WallpaperInfo>();
            if (allWallpapers.Count == 0) return;

            var current = GetActiveWallpaper(monitorDeviceId);
            var candidates = allWallpapers.Where(w => w.Id != current?.Id).ToList();
            if (candidates.Count == 0) candidates = allWallpapers.ToList();

            var pick = candidates[Random.Shared.Next(candidates.Count)];
            await SetWallpaperAsync(monitorDeviceId, pick);
            Log.Information("Random wallpaper selected: '{Name}' on {Monitor}", pick.Name, monitorDeviceId);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "SetRandomWallpaperAsync failed for monitor {Monitor}", monitorDeviceId);
        }
    }

    public void SetVolume(float volume)
    {
        foreach (var (deviceId, state) in _monitorStates)
        {
            if (volume < 0)
            {
                state.Provider?.SetVolume(-1);
            }
            else
            {
                ApplyAudioToMonitor(deviceId, state.Provider);
            }
        }
    }

    public void SetMonitorVolume(string monitorDeviceId, int volume)
    {
        volume = Math.Clamp(volume, 0, 100);
        if (!_settingsService.Settings.MonitorAssignments.TryGetValue(monitorDeviceId, out var assignment))
        {
            assignment = new Configuration.MonitorAssignment();
            _settingsService.Settings.MonitorAssignments[monitorDeviceId] = assignment;
        }
        assignment.Volume = volume;
        _ = _settingsService.SaveAsync();

        if (_monitorStates.TryGetValue(monitorDeviceId, out var state) && state.Provider != null)
        {
            ApplyAudioToMonitor(monitorDeviceId, state.Provider);
        }
        Log.Information("Monitor {DeviceId} volume set to {Volume}%", monitorDeviceId, volume);
    }

    public void SetMonitorMuted(string monitorDeviceId, bool muted)
    {
        if (!_settingsService.Settings.MonitorAssignments.TryGetValue(monitorDeviceId, out var assignment))
        {
            assignment = new Configuration.MonitorAssignment();
            _settingsService.Settings.MonitorAssignments[monitorDeviceId] = assignment;
        }
        assignment.AudioMuted = muted;
        _ = _settingsService.SaveAsync();

        if (_monitorStates.TryGetValue(monitorDeviceId, out var state) && state.Provider != null)
        {
            ApplyAudioToMonitor(monitorDeviceId, state.Provider);
        }
        Log.Information("Monitor {DeviceId} audio {State}", monitorDeviceId, muted ? "muted" : "unmuted");
    }

    public int GetMonitorVolume(string monitorDeviceId)
    {
        if (_settingsService.Settings.MonitorAssignments.TryGetValue(monitorDeviceId, out var assignment) && assignment.Volume.HasValue)
        {
            return assignment.Volume.Value;
        }
        return _settingsService.Settings.Audio.Volume;
    }

    public bool IsMonitorMuted(string monitorDeviceId)
    {
        if (!_settingsService.Settings.Audio.Enabled)
            return true;

        if (_settingsService.Settings.MonitorAssignments.TryGetValue(monitorDeviceId, out var assignment) && assignment.AudioMuted.HasValue)
        {
            return assignment.AudioMuted.Value;
        }
        return false;
    }

    private void ConfigurePlayer(VideoWallpaperProvider player, string id)
    {
        var settings = _settingsService.Settings;
        player.AudioEnabled = settings.Audio.Enabled && !IsMonitorMuted(id);
        player.HardwareAccelerationEnabled = settings.Playback.HardwareAcceleration;
        player.FadeInOnLoad = settings.Playback.FadeInOnLoad;
        var effects = settings.MonitorAssignments.GetValueOrDefault(id)?.Effects;
        var global = settings.Effects;
        var (brightness, contrast, saturation, temperature) = effects?.Resolve(global) ??
            (global.Brightness, global.Contrast, global.Saturation, global.ColorTemperature);
        // Start directly in VLC when the profile already needs its adjustment filter.
        player.UseWindowsPlayer = settings.Playback.UseWindowsPlayer &&
            !settings.AmbientDim.Enabled && Math.Abs(brightness - 1) < .01 &&
            Math.Abs(contrast - 1) < .01 && Math.Abs(saturation - 1) < .01 && temperature == 0;
    }

    private void ApplyAudioToMonitor(string monitorDeviceId, IWallpaperProvider? provider)
    {
        if (provider == null) return;

        bool masterEnabled = _settingsService.Settings.Audio.Enabled;
        bool isMuted = !masterEnabled || IsMonitorMuted(monitorDeviceId);

        if (isMuted)
        {
            provider.SetVolume(-1);
        }
        else
        {
            int vol = GetMonitorVolume(monitorDeviceId);
            provider.SetVolume(vol / 100f);
        }
    }

    private void SaveProviderPosition(string monitorDeviceId, IWallpaperProvider provider)
    {
        var pos = provider.PlaybackPosition;
        if (pos > TimeSpan.Zero)
        {
            var assignments = _settingsService.Settings.MonitorAssignments;
            if (assignments.TryGetValue(monitorDeviceId, out var assignment))
            {
                assignment.SavedPositionSeconds = pos.TotalSeconds;
            }
        }
    }

    public bool IsWallpaperActive(string wallpaperId)
    {
        return _monitorStates.Values.Any(s => s.Wallpaper != null && s.Wallpaper.Id == wallpaperId);
    }

    public IReadOnlyList<WallpaperInfo> GetAllActiveWallpapers()
    {
        return _monitorStates.Values
            .Where(s => s.Wallpaper != null)
            .Select(s => s.Wallpaper!)
            .ToList();
    }

    public WallpaperInfo? GetActiveWallpaper(string monitorDeviceId)
    {
        if (_monitorStates.TryGetValue(SpanDeviceId, out var spanState))
        {
            return spanState.Wallpaper;
        }
        return _monitorStates.TryGetValue(monitorDeviceId, out var state) ? state.Wallpaper : null;
    }

    public async Task HandleMonitorChangeAsync()
    {
        if (_monitorService.Monitors.Count == 0)
        {
            Log.Debug("No monitors currently detected (displays may be entering standby). Preserving wallpaper states.");
            return;
        }

        // Only re-init WorkerW when the handle is truly gone. Calling Initialize() every
        // display-change sends 0x052C to Progman, which itself triggers another
        // DisplaySettingsChanged — creating a loop that wipes image/GIF paints.
        if (!_workerW.IsAttached)
        {
            Log.Information("WorkerW handle lost during monitor change, re-initializing...");
            _workerW.Initialize();
        }

        if (_monitorStates.TryGetValue(SpanDeviceId, out var spanState))
        {
            var bounds = DisplayLayout.SpanBounds(_monitorService.Monitors);
            int minX = bounds.X, minY = bounds.Y, spanWidth = bounds.Width, spanHeight = bounds.Height;

            spanState.Host?.Reposition(minX, minY, spanWidth, spanHeight);
            spanState.Provider?.Resize(spanWidth, spanHeight);
            if (spanState.Provider is ImageWallpaperProvider or GifWallpaperProvider or SceneWallpaperProvider)
            {
                spanState.Host?.Repaint();
            }
            return;
        }

        var removedDeviceIds = _monitorStates.Keys
            .Where(id => id != SpanDeviceId && !_monitorService.Monitors.Any(m => m.DeviceId == id))
            .ToList();

        foreach (var deviceId in removedDeviceIds)
        {
            Log.Information("Monitor {DeviceId} is no longer connected. Cleaning up wallpaper.", deviceId);
            await RemoveWallpaperAsync(deviceId);
        }

        foreach (var state in _monitorStates.Values)
        {
            var monitor = _monitorService.Monitors.FirstOrDefault(m => m.DeviceId == state.MonitorDeviceId);
            if (monitor != null)
            {
                state.Host?.Reposition(monitor.Bounds.X, monitor.Bounds.Y,
                    monitor.Bounds.Width, monitor.Bounds.Height);
                state.Provider?.Resize(monitor.Bounds.Width, monitor.Bounds.Height);

                // Image/GIF providers render via WM_PAINT. After Windows refreshes the
                // desktop layer on DisplaySettingsChanged, the painted content is lost.
                // Force a repaint so the wallpaper reappears immediately.
                if (state.Provider is ImageWallpaperProvider or GifWallpaperProvider or SceneWallpaperProvider)
                {
                    state.Host?.Repaint();
                }
            }
        }
    }

    public async Task RecoverFromExplorerRestartAsync()
    {
        Log.Information("Recovering from Explorer restart");

        await Task.Delay(1000);

        if (!_workerW.Reinitialize())
        {
            Log.Error("Failed to reinitialize WorkerW after Explorer restart");
            return;
        }

        var activeAssignments = _monitorStates.Values
            .Where(s => s.Wallpaper != null)
            .Select(s => (s.MonitorDeviceId, s.Wallpaper!))
            .ToList();

        foreach (var (monitorId, wallpaper) in activeAssignments)
        {
            try
            {
                await SetWallpaperAsync(monitorId, wallpaper);
                Log.Information("Restored wallpaper '{Name}' after Explorer restart", wallpaper.Name);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to restore wallpaper on {DeviceId} after Explorer restart", monitorId);
            }
        }
    }

    public async Task ReloadActiveWallpapersAsync()
    {
        Log.Information("Reloading active wallpapers across all monitors");
        var activeEntries = _monitorStates
            .Where(kv => kv.Value.Provider is VideoWallpaperProvider { State: not WallpaperState.Unloaded })
            .Select(kv => (DeviceId: kv.Key, Wallpaper: kv.Value.Wallpaper!))
            .ToList();

        foreach (var (deviceId, wallpaper) in activeEntries)
        {
            await SetWallpaperAsync(deviceId, wallpaper, skipSave: true);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        foreach (var state in _monitorStates.Values)
        {
            try
            {
                state.Provider?.UnloadAsync().GetAwaiter().GetResult();
                state.Provider?.Dispose();
                state.Host?.Dispose();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Error disposing wallpaper state for {DeviceId}", state.MonitorDeviceId);
            }
        }
        _monitorStates.Clear();
    }

    private sealed class MonitorWallpaperState
    {
        public required string MonitorDeviceId { get; init; }
        public required WallpaperInfo Wallpaper { get; init; }
        public WallpaperHostWindow? Host { get; init; }
        public IWallpaperProvider? Provider { get; init; }
    }
}
