using MorpheX.Core.Configuration;
using MorpheX.Core.Detection;
using MorpheX.Core.Models;
using Serilog;

namespace MorpheX.Core.Services;

public interface IPlaybackService : IDisposable
{
    void Start();
    void Stop();

    IReadOnlyDictionary<string, bool> MonitorPauseStates { get; }

    bool IsManuallyPaused { get; }

    void Pause();

    void Resume();

    void PollNow();
    void SetDisplayOff(bool off);
    void SetSessionLocked(bool locked);
}

public sealed class PlaybackService : IPlaybackService
{
    private readonly IWallpaperService _wallpaperService;
    private readonly IMonitorService _monitorService;
    private readonly ISettingsService _settingsService;
    private readonly FullscreenDetector _fullscreenDetector = new();
    private bool _locked, _displayOff;
    private readonly Func<uint>? _otherAudio;
    private readonly Func<MonitorInfo, string?> _foregroundApp;
    private readonly AudioMuteRule _audioRule = new();
    private nint _lastWindow;
    private uint _lastPid;
    private string? _lastApp;

    private Timer? _pollTimer;
    private bool _disposed;
    private bool _isManuallyPaused;
    private int _pollInProgress;
    private readonly SynchronizationContext? _owner = SynchronizationContext.Current;
    private int _queued;

    private readonly Dictionary<string, bool> _monitorPaused = new();

    public IReadOnlyDictionary<string, bool> MonitorPauseStates => _monitorPaused;
    public bool IsManuallyPaused => _isManuallyPaused;

    public PlaybackService(IWallpaperService wallpaperService,
                            IMonitorService monitorService,
                            ISettingsService settingsService, Func<uint>? otherAudio = null,
                            Func<MonitorInfo, string?>? foregroundApp = null)
    {
        _otherAudio = otherAudio;
        _foregroundApp = foregroundApp ?? GetForegroundApp;
        _wallpaperService = wallpaperService;
        _monitorService = monitorService;
        _settingsService = settingsService;
    }

    public void Start()
    {
        _pollTimer = new Timer(_ => PollNow(), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        Log.Debug("PlaybackService started — per-monitor polling active");
    }

    public void Stop()
    {
        _pollTimer?.Dispose();
        _pollTimer = null;
    }

    public void Pause()
    {
        _isManuallyPaused = true;
        PollNow();
        Log.Information("PlaybackService: all wallpapers manually paused");
    }

    public void Resume()
    {
        _isManuallyPaused = false;
        PollNow();
    }

    public void SetDisplayOff(bool off)
    {
        _displayOff = off;
        PollNow();
    }

    public void SetSessionLocked(bool locked)
    {
        _locked = locked;
        PollNow();
    }

    public void PollNow()
    {
        if (_disposed) return;
        if (_owner == null || SynchronizationContext.Current == _owner)
        {
            PollState(null);
            return;
        }
        if (Interlocked.Exchange(ref _queued, 1) != 0) return;
        _owner.Post(_ =>
        {
            Volatile.Write(ref _queued, 0);
            if (!_disposed) PollState(null);
        }, null);
    }

    public void RefreshAfterProfileChange()
    {
        _audioRule.Reset();
        PollNow();
    }

    private void PollState(object? state)
    {
        // Timer callbacks can overlap when desktop/window enumeration is slow. A
        // second pass racing the first can otherwise pause and resume a monitor out
        // of order, particularly while displays are being reconfigured.
        if (Interlocked.Exchange(ref _pollInProgress, 1) != 0)
        {
            return;
        }

        try
        {

            if (!_wallpaperService.IsAnyPlaying && !_monitorPaused.Values.Any(v => v))
            {
                _audioRule.Reset();
                return;
            }

            var settings = _settingsService.Settings.Performance;
            bool pauseAll = _isManuallyPaused || _locked || _displayOff || BatteryDetector.ShouldPause(settings);
            var audio = _settingsService.Settings.Audio;
            bool checkAudio = !pauseAll && audio.Enabled && audio.MuteOnOtherAudio;
            // Evaluate once for all screens. A muted first screen must not affect
            // detection on a second one, and a span has only one audio source.
            bool spanned = _wallpaperService.GetActiveWallpaper(IWallpaperService.SpanDeviceId) != null;
            bool eligible = checkAudio && _monitorService.Monitors.Any(m =>
            {
                string id = spanned ? IWallpaperService.SpanDeviceId : m.DeviceId;
                return _wallpaperService.GetActiveWallpaper(id)?.Type is WallpaperType.Video or WallpaperType.Scene &&
                       !_wallpaperService.IsMonitorMuted(id) && _wallpaperService.GetMonitorVolume(id) > 0;
            });
            if (!eligible) _audioRule.Reset();
            bool muteAll = eligible && _audioRule.Sample(_otherAudio?.Invoke() ?? 0, Environment.TickCount64);

            var monitors = _monitorService.Monitors;
            foreach (var id in _monitorPaused.Keys.Where(id => spanned
                         ? id != IWallpaperService.SpanDeviceId
                         : !monitors.Any(m => m.DeviceId == id)).ToArray())
            {
                _monitorPaused.Remove(id);
                _wallpaperService.SetTemporaryMute(id, false);
            }
            bool pauseSpan = pauseAll, muteSpan = false;
            var playlist = _settingsService.Settings.Playlist;
            for (int i = 0; i < monitors.Count; i++)
            {
                var monitor = monitors[i];
                string target = spanned ? IWallpaperService.SpanDeviceId : monitor.DeviceId;
                var active = _wallpaperService.GetActiveWallpaper(target);
                // A still image has no playback to suspend. Only check covering
                // windows when the result can affect playback or playlist timing.
                if (active == null || (active.Type == WallpaperType.Image && !pauseAll &&
                    !(playlist.Enabled && playlist.SkipWhenPaused)))
                {
                    if (_monitorPaused.Remove(target, out bool paused) && paused && active != null)
                        _wallpaperService.ResumeMonitor(target);
                    _wallpaperService.SetTemporaryMute(target, false);
                    continue;
                }
                var appRule = pauseAll ? null : ForegroundRule(monitor, settings);
                bool shouldPause = pauseAll || (appRule.HasValue
                    ? appRule == AppPlaybackAction.Pause
                    : IsCovered(monitor, GetEffectivePauseRule(monitor.DeviceId, settings)));
                bool mute = muteAll || appRule == AppPlaybackAction.Mute;

                // One shared video can only pause or resume as a whole.
                if (spanned)
                {
                    pauseSpan |= shouldPause;
                    muteSpan |= mute;
                    if (i < monitors.Count - 1) continue;
                    shouldPause = pauseSpan;
                    mute = muteSpan;
                }
                _wallpaperService.SetTemporaryMute(target, mute);
                // A replacement player can start while its display is already covered.
                bool wasPaused = _monitorPaused.GetValueOrDefault(target);
                if (shouldPause && (!wasPaused || _wallpaperService.IsPlaying(target)))
                    _wallpaperService.PauseMonitor(target);
                else if (!shouldPause && wasPaused)
                    _wallpaperService.ResumeMonitor(target);
                _monitorPaused[target] = shouldPause;
            }
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "PlaybackService poll error (non-fatal)");
        }
        finally
        {
            Volatile.Write(ref _pollInProgress, 0);
        }
    }

    private PauseRule GetEffectivePauseRule(string monitorDeviceId, PerformanceSettings settings)
    {
        if (_settingsService.Settings.MonitorAssignments.TryGetValue(monitorDeviceId, out var assignment)
            && assignment.PauseRule.HasValue)
        {
            return assignment.PauseRule.Value;
        }
        return settings.PauseRule;
    }

    private bool IsAnyWindowFocusedOnMonitor(Models.MonitorInfo monitor)
    {
        var fgWindow = Desktop.NativeMethods.GetForegroundWindow();
        if (fgWindow == IntPtr.Zero) return false;

        if (ShellWindowHelper.IsShellOrDesktopWindow(fgWindow))
            return false;

        if (!Desktop.NativeMethods.IsWindowVisible(fgWindow) || Desktop.NativeMethods.IsIconic(fgWindow))
            return false;

        if (!Desktop.NativeMethods.GetWindowRect(fgWindow, out var wr)) return false;
        var winRect = wr.ToRectangle();
        if (winRect.Width < 100 || winRect.Height < 100) return false;

        if (!monitor.Bounds.IntersectsWith(winRect)) return false;

        var windowMonitor = Desktop.NativeMethods.MonitorFromWindow(fgWindow,
            Desktop.NativeMethods.MONITOR_DEFAULTTONEAREST);
        if (windowMonitor != IntPtr.Zero && monitor.Handle != IntPtr.Zero)
        {
            return windowMonitor == monitor.Handle;
        }

        return true;
    }

    private bool IsCovered(MonitorInfo monitor, PauseRule rule)
    {
        if (rule == PauseRule.Never) return false;
        if (rule == PauseRule.OnAnyFocused) return IsAnyWindowFocusedOnMonitor(monitor);
        if (rule == PauseRule.OnCompletelyCovered) return FullscreenDetector.IsCovered(monitor.WorkArea);
        _fullscreenDetector.Check(monitor.Bounds, monitor.WorkArea, monitor.Handle,
            out bool fullscreen, out bool maximized);
        return fullscreen || (rule == PauseRule.OnMaximized && maximized);
    }

    private AppPlaybackAction? ForegroundRule(MonitorInfo monitor, PerformanceSettings settings)
    {
        if (settings.AppRules is not { Count: > 0 } || _foregroundApp(monitor) is not { } app) return null;
        foreach (var (name, action) in settings.AppRules)
            if (name.Equals(app, StringComparison.OrdinalIgnoreCase)) return action;
        return null;
    }

    private string? GetForegroundApp(MonitorInfo monitor)
    {
        if (!IsAnyWindowFocusedOnMonitor(monitor)) return null;
        var window = Desktop.NativeMethods.GetForegroundWindow();
        Desktop.NativeMethods.GetWindowThreadProcessId(window, out uint pid);
        if (window != _lastWindow || pid != _lastPid)
        {
            _lastWindow = window;
            _lastPid = pid;
            _lastApp = null;
            try
            {
                using var process = System.Diagnostics.Process.GetProcessById((int)pid);
                _lastApp = process.ProcessName + ".exe";
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // The foreground process exited or Windows restricted access.
                return null;
            }
        }
        return _lastApp;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}

// One-second polling is shared with playback rules. Extra PollNow calls from
// controls cannot turn a single notification into two independent observations.
internal sealed class AudioMuteRule
{
    private uint _candidate;
    private long _firstSeen;
    private long _muteUntil;

    public void Reset() => (_candidate, _firstSeen, _muteUntil) = (0, 0, 0);

    public bool Sample(uint processId, long now)
    {
        if (processId == 0)
            _candidate = 0;
        else if (now < _muteUntil)
            _muteUntil = now + 4000;
        else if (processId != _candidate || now - _firstSeen > 2200)
            (_candidate, _firstSeen) = (processId, now);
        else if (now - _firstSeen >= 750)
            _muteUntil = now + 4000;

        return now < _muteUntil;
    }
}
