using LibVLCSharp.Shared;
using MorpheX.Core.Models;
using Serilog;

namespace MorpheX.Core.Providers;

public sealed class VideoWallpaperProvider : IWallpaperProvider
{
    // Decoder options belong to the VLC instance. Share one engine per mode
    // across all displays, creating the second only when the user switches.
    private static readonly Lazy<LibVLC> Hardware = new(() => CreateEngine(true));
    private static readonly Lazy<LibVLC> Software = new(() => CreateEngine(false));

    public WallpaperType Type => WallpaperType.Video;

    public IReadOnlyList<string> SupportedExtensions { get; } = new[]
    {
        ".mp4", ".webm", ".mkv", ".mov", ".avi"
    };

    private MediaPlayer? _mediaPlayer;
    private Media? _media;
    private IntPtr _hostHandle;
    private TimeSpan _resumePosition = TimeSpan.Zero;
    private ScalingMode _scaling = ScalingMode.Fill;
    private int _lastWidth;
    private int _lastHeight;
    private bool _disposed;
    private WindowsVideoPlayer? _windows;
    private WallpaperInfo? _wallpaper;
    private float _volume = -1;
    private float _rate = 1;
    internal bool UseWindowsPlayer { get; set; } = true;
    internal bool IsWindowsPlayer => _windows != null;
    internal uint RenderedFrames => _windows?.RenderedFrames() ?? 0;

    public WallpaperState State { get; private set; } = WallpaperState.Unloaded;
    public string? ErrorMessage { get; private set; }

    public bool AudioEnabled { get; set; } = false;

    public bool HardwareAccelerationEnabled { get; set; } = true;

    public TimeSpan PlaybackPosition
    {
        get
        {
            if (_windows != null && State == WallpaperState.Playing) return _windows.Position;
            if (_mediaPlayer is { IsPlaying: true })
                return TimeSpan.FromMilliseconds(_mediaPlayer.Time);
            return _resumePosition;
        }
    }

    public void SetResumePosition(TimeSpan position)
    {
        _resumePosition = position;
    }

    public async Task LoadAsync(WallpaperInfo wallpaper, IntPtr hostHandle,
                                 int width, int height, ScalingMode scaling,
                                 CancellationToken ct = default)
    {
        State = WallpaperState.Loading;
        _hostHandle = hostHandle;
        _wallpaper = wallpaper;
        _volume = AudioEnabled ? 1 : -1;
        ct.ThrowIfCancellationRequested();
        if (UseWindowsPlayer && HardwareAccelerationEnabled &&
            Path.IsPathFullyQualified(wallpaper.EffectivePath) &&
            Path.GetExtension(wallpaper.EffectivePath).Equals(".mp4", StringComparison.OrdinalIgnoreCase) &&
            SynchronizationContext.Current is { } context)
        {
            _windows = new WindowsVideoPlayer(context, SwitchToVlc);
            _scaling = scaling;
            _lastWidth = width;
            _lastHeight = height;
            try
            {
                _windows.Open(wallpaper.EffectivePath, hostHandle, width, height, scaling, _resumePosition, FadeInOnLoad);
                Log.Information("Using Windows Media Engine for video playback");
                State = WallpaperState.Playing;
                return;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Windows video initialization failed, using VLC");
                _windows.Dispose();
                _windows = null;
            }
        }
        await LoadVlcAsync(wallpaper, hostHandle, width, height, scaling, ct);
    }

    private void SwitchToVlc(WindowsVideoPlayer player, Exception? reason)
    {
        if (player != _windows || _wallpaper == null || _disposed) return;
        Log.Information(reason, "Switching video to VLC");
        var paused = State == WallpaperState.Paused;
        var position = PlaybackPosition;
        if (position > TimeSpan.Zero) _resumePosition = position;
        _windows = null;
        player.Dispose();
        _ = StartFallbackAsync(_wallpaper, paused);
    }

    private async Task StartFallbackAsync(WallpaperInfo wallpaper, bool paused)
    {
        try
        {
            var load = LoadVlcAsync(wallpaper, _hostHandle, _lastWidth, _lastHeight, _scaling, default, fallback: true);
            SetVolume(_volume);
            SetPlaybackRate(_rate);
            var replacement = _mediaPlayer;
            await load;
            if (paused && replacement == _mediaPlayer && State == WallpaperState.Playing) Pause();
        }
        catch (Exception ex) { Log.Error(ex, "VLC fallback failed"); }
    }

    private async Task LoadVlcAsync(WallpaperInfo wallpaper, IntPtr hostHandle,
                                    int width, int height, ScalingMode scaling, CancellationToken ct, bool fallback = false)
    {

        try
        {
            var engine = HardwareAccelerationEnabled ? Hardware.Value : Software.Value;
            ct.ThrowIfCancellationRequested();

            _media = new Media(engine, wallpaper.EffectivePath, FromType.FromPath);
            _media.AddOption(":no-video-title-show");
            _media.AddOption(":input-repeat=65535");
            _media.AddOption(":no-mouse-events");
            _media.AddOption(":file-caching=300");
            _media.AddOption(":clock-jitter=0");
            _media.AddOption(":clock-synchro=0");

            _mediaPlayer = new MediaPlayer(_media)
            {
                Hwnd = hostHandle,
                EnableMouseInput = false,
                EnableKeyInput = false,
                Volume = AudioEnabled ? (int)Math.Round(Math.Clamp(_volume, 0, 1) * 100) : 0,
                Mute = !AudioEnabled
            };

            ApplyScaling(scaling, width, height);

            _mediaPlayer.EncounteredError += (_, _) =>
            {
                ErrorMessage = "Video playback error (hardware acceleration or format unsupported)";
                State = WallpaperState.Error;
                Log.Error("LibVLC encountered error for: {Path}", wallpaper.EffectivePath);
            };

            _mediaPlayer.EndReached += (_, _) =>
            {
                Task.Run(() =>
                {
                    try
                    {
                        if (_mediaPlayer != null && State == WallpaperState.Playing)
                        {
                            _mediaPlayer.Stop();
                            _mediaPlayer.Play();
                        }
                    }
                    catch { }
                });
            };

            if (!_mediaPlayer.Play()) throw new InvalidOperationException("VLC could not start video playback.");
            State = WallpaperState.Playing;

            if (_resumePosition > TimeSpan.Zero)
            {
                var player = _mediaPlayer;
                await Task.Delay(200, ct);
                if (_mediaPlayer != player || State != WallpaperState.Playing) return;
                if (_mediaPlayer.IsPlaying && _mediaPlayer.IsSeekable)
                {
                    _mediaPlayer.Time = (long)_resumePosition.TotalMilliseconds;
                    Log.Debug("Video resumed at position: {Position}", _resumePosition);
                }
                _resumePosition = TimeSpan.Zero;
            }

            Log.Information("VideoProvider loaded: {Path}", wallpaper.EffectivePath);

            if (FadeInOnLoad && !fallback) _ = FadeInAsync(_mediaPlayer);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ErrorMessage = $"Failed to load video: {ex.Message}";
            State = WallpaperState.Error;
            Log.Error(ex, "VideoProvider load failed: {Path}", wallpaper.EffectivePath);
            throw;
        }
    }

    public void Pause()
    {
        if (State != WallpaperState.Playing) return;
        if (_windows is { } player)
        {
            _resumePosition = player.Position;
            try { player.Pause(); State = WallpaperState.Paused; return; }
            catch (Exception ex) { SwitchToVlc(player, ex); }
        }

        if (_mediaPlayer != null)
        {
            if (_mediaPlayer.IsPlaying)
                _resumePosition = TimeSpan.FromMilliseconds(_mediaPlayer.Time);

            _mediaPlayer.SetPause(true);
        }

        State = WallpaperState.Paused;
        Log.Debug("Video paused at {Position}", _resumePosition);
    }

    public void Resume()
    {
        if (State != WallpaperState.Paused) return;
        if (_windows is { } player)
        {
            State = WallpaperState.Playing;
            try { player.Resume(_resumePosition == TimeSpan.Zero); }
            catch (Exception ex) { SwitchToVlc(player, ex); }
            return;
        }

        if (_mediaPlayer != null)
        {
            if (_resumePosition == TimeSpan.Zero && _mediaPlayer.IsSeekable)
            {
                _mediaPlayer.Time = 0;
            }
            _mediaPlayer.SetPause(false);
        }

        State = WallpaperState.Playing;
        Log.Debug("Video resumed");

        // Volume fade-in: ramp from 0 → target over ~800 ms so audio doesn't slam back
        if (AudioEnabled && _mediaPlayer != null)
        {
            int targetVolume = _mediaPlayer.Volume;
            _ = Task.Run(async () =>
            {
                try
                {
                    const int steps = 16;
                    _mediaPlayer.Volume = 0;
                    for (int i = 1; i <= steps; i++)
                    {
                        if (State != WallpaperState.Playing) break;
                        _mediaPlayer.Volume = (int)Math.Round(targetVolume * (i / (float)steps));
                        await Task.Delay(50);
                    }
                }
                catch { }
            });
        }
    }

    public void SetVolume(float volume)
    {
        _volume = volume;
        AudioEnabled = volume >= 0;
        if (_windows is { } player)
        {
            try { player.SetVolume(volume); }
            catch (Exception ex) { SwitchToVlc(player, ex); }
            return;
        }
        if (_mediaPlayer == null) return;

        if (volume < 0)
        {
            AudioEnabled = false;
            _mediaPlayer.Mute = true;
        }
        else
        {
            AudioEnabled = true;
            _mediaPlayer.Volume = Math.Clamp((int)Math.Round(volume * 100), 0, 100);
            _mediaPlayer.Mute = false;
        }
    }

    // ─── Effects & Rate ────────────────────────────────────────────────────

    /// <summary>Whether fade-in should play when wallpaper first loads.</summary>
    public bool FadeInOnLoad { get; set; } = true;

    private bool _adjustActive;
    private bool _adjustEnabled;
    private float _brightness = 1;
    private float _fade = 1;

    private void EnableAdjust(bool enabled)
    {
        if (_mediaPlayer == null || enabled == _adjustEnabled) return;
        _mediaPlayer.SetAdjustInt(VideoAdjustOption.Enable, enabled ? 1 : 0);
        _adjustEnabled = enabled;
    }

    private async Task FadeInAsync(MediaPlayer player)
    {
        // Enable the filter once per transition. Preserve any display-specific
        // brightness chosen during the fade, and never touch a replacement player.
        try
        {
            EnableAdjust(true);
            for (int step = 0; step < 10 && State == WallpaperState.Playing; step++)
            {
                _fade = step / 10f;
                player.SetAdjustFloat(VideoAdjustOption.Brightness, _brightness * _fade);
                await Task.Delay(50);
                if (player != _mediaPlayer) return;
            }
            _fade = 1;
            player.SetAdjustFloat(VideoAdjustOption.Brightness, _brightness);
            EnableAdjust(_adjustActive);
        }
        catch (Exception ex) { Log.Debug(ex, "Video fade interrupted"); }
    }

    /// <summary>
    /// Apply VLC Adjust filter for brightness / contrast / saturation / hue.
    /// Pass all 1.0 / 0 to disable the filter.
    /// </summary>
    public void SetVlcAdjust(float brightness, float contrast, float saturation, float hue)
    {
        bool isDefault = Math.Abs(brightness - 1f) < 0.01f &&
                         Math.Abs(contrast  - 1f) < 0.01f &&
                         Math.Abs(saturation - 1f) < 0.01f &&
                         Math.Abs(hue) < 0.5f;

        if (!isDefault && _windows is { } player)
            SwitchToVlc(player, null);
        if (_mediaPlayer == null) return;
        _adjustActive = !isDefault;
        _brightness = Math.Clamp(brightness, 0f, 2f);
        EnableAdjust(_adjustActive || _fade < 1);
        if (!_adjustEnabled) return;
        _mediaPlayer.SetAdjustFloat(VideoAdjustOption.Brightness, _brightness * _fade);
        _mediaPlayer.SetAdjustFloat(VideoAdjustOption.Contrast, Math.Clamp(contrast, 0f, 2f));
        _mediaPlayer.SetAdjustFloat(VideoAdjustOption.Saturation, Math.Clamp(saturation, 0f, 3f));
        _mediaPlayer.SetAdjustFloat(VideoAdjustOption.Hue, Math.Clamp(hue, -180f, 180f));
    }

    /// <summary>Set playback speed (0.25 – 2.0). 1.0 = normal.</summary>
    public void SetPlaybackRate(float rate)
    {
        _rate = Math.Clamp(rate, 0.25f, 2.0f);
        if (_windows is { } player)
        {
            try { player.SetRate(_rate); }
            catch (Exception ex) { SwitchToVlc(player, ex); }
            return;
        }
        if (_mediaPlayer == null) return;
        _mediaPlayer.SetRate(Math.Clamp(rate, 0.25f, 2.0f));
    }

    public void ApplyScaling(ScalingMode scaling, int width, int height)
    {
        _scaling = scaling;
        if (width > 0) _lastWidth = width;
        if (height > 0) _lastHeight = height;
        if (_windows is { } player)
        {
            try { player.Resize(scaling, _lastWidth, _lastHeight); }
            catch (Exception ex) { SwitchToVlc(player, ex); }
            return;
        }
        if (_mediaPlayer == null) return;

        int w = _lastWidth;
        int h = _lastHeight;

        switch (scaling)
        {
            case ScalingMode.Stretch:
                // Stretch (Fill): Forces video to fill display grid, which may warp aspect ratio
                _mediaPlayer.CropGeometry = null;
                _mediaPlayer.AspectRatio = (w > 0 && h > 0) ? $"{w}:{h}" : null;
                break;

            case ScalingMode.Fit:
                // Fit to Screen (Letterbox/Contain): Preserves uncropped frame with neutral bars
                _mediaPlayer.CropGeometry = null;
                _mediaPlayer.AspectRatio = null;
                break;

            case ScalingMode.Fill:
            default:
                // Crop to Center (Center Crop): Zooms in uniformly to fill screen without distortion, cropping outer edges
                _mediaPlayer.CropGeometry = (w > 0 && h > 0) ? $"{w}:{h}" : null;
                _mediaPlayer.AspectRatio = null;
                break;
        }
        Log.Information("Applied video scaling mode: {Mode} ({W}x{H})", scaling, w, h);
    }

    public void Resize(int width, int height)
    {
        _lastWidth = width;
        _lastHeight = height;
        ApplyScaling(_scaling, width, height);
    }

    public Task UnloadAsync()
    {
        if (_windows is { } player)
        {
            if (State == WallpaperState.Playing) _resumePosition = player.Position;
            _windows = null;
            player.Dispose();
        }
        _wallpaper = null;
        State = WallpaperState.Stopping;
        _adjustActive = _adjustEnabled = false;
        _fade = _brightness = 1;

        try
        {
            if (_mediaPlayer != null)
            {
                if (_mediaPlayer.IsPlaying)
                    _resumePosition = TimeSpan.FromMilliseconds(_mediaPlayer.Time);

                _mediaPlayer.Stop();
                _mediaPlayer.Hwnd = IntPtr.Zero;
                _mediaPlayer.Dispose();
                _mediaPlayer = null;
            }

            _media?.Dispose();
            _media = null;

            _hostHandle = IntPtr.Zero;
            ErrorMessage = null;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Error during VideoProvider unload");
        }

        State = WallpaperState.Unloaded;
        Log.Debug("VideoProvider unloaded (saved position: {Position})", _resumePosition);
        return Task.CompletedTask;
    }

    internal Task ReloadAsync(WallpaperInfo wallpaper, IntPtr host) =>
        LoadAsync(wallpaper, host, _lastWidth, _lastHeight, _scaling);

    internal static LibVLC GetSharedLibVLC() => Hardware.Value;

    private static LibVLC CreateEngine(bool hardware)
    {
        LibVLCSharp.Shared.Core.Initialize();
        List<string> options =
        [
                "--quiet",
                "--no-osd",
                "--no-snapshot-preview",
                "--no-stats",
                "--no-sub-autodetect-file",
                "--no-disable-screensaver",
                "--no-video-title-show",
                "--file-caching=300",
                "--live-caching=0",
                "--disc-caching=0",
                "--network-caching=0",
                "--clock-jitter=0",
                "--clock-synchro=0",
                "--no-spu",
                "--avcodec-threads=2"
        ];
        if (hardware)
            options.AddRange(["--avcodec-hw=any", "--vout=direct3d11", "--directx-hw-yuv", "--direct3d11-hw-blending"]);
        else
            options.Add("--avcodec-hw=none");
        return new LibVLC(options.ToArray());
    }

    /// <summary>
    /// Probes a video file's dimensions and duration using native Windows Media Properties (WinRT).
    /// Returns (width, height, durationSeconds) or null if unable to determine.
    /// </summary>
    public static async Task<(int width, int height, double? durationSeconds)?> ProbeVideoMetadataAsync(string filePath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return null;

        try
        {
            var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(filePath);
            var props = await file.Properties.GetVideoPropertiesAsync();
            if (props.Width > 0 && props.Height > 0)
            {
                double? duration = props.Duration.TotalSeconds > 0 ? props.Duration.TotalSeconds : null;
                return ((int)props.Width, (int)props.Height, duration);
            }
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Failed to probe video metadata for {Path}", filePath);
        }

        return null;
    }

    /// <summary>
    /// Probes a video file's tracks to extract pixel width and height asynchronously.
    /// Returns (width, height) or null if unable to determine.
    /// </summary>
    public static async Task<(int width, int height)?> ProbeVideoDimensionsAsync(string filePath, CancellationToken ct = default)
    {
        var meta = await ProbeVideoMetadataAsync(filePath, ct);
        return meta.HasValue ? (meta.Value.width, meta.Value.height) : null;
    }

    /// <summary>
    /// Probes a video file to extract pixel width and height synchronously.
    /// Returns (width, height) or null if unable to determine.
    /// </summary>
    public static (int width, int height)? ProbeVideoDimensions(string filePath)
    {
        try
        {
            return Task.Run(async () => await ProbeVideoDimensionsAsync(filePath)).GetAwaiter().GetResult();
        }
        catch
        {
            return null;
        }
    }


    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnloadAsync().GetAwaiter().GetResult();
    }
}
