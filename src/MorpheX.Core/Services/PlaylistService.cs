using MorpheX.Core.Configuration;
using MorpheX.Core.Models;
using Serilog;

namespace MorpheX.Core.Services;

public interface IPlaylistService : IDisposable
{
    void Start();
    void Stop();
    void UpdateSettings();
    Task TriggerNextWallpaperAsync();
    Task TriggerPreviousWallpaperAsync();
    Task TriggerRandomWallpaperAsync();
}

public sealed class PlaylistService : IPlaylistService
{
    private readonly IWallpaperService _wallpaperService;
    private readonly ILibraryService _libraryService;
    private readonly IMonitorService _monitorService;
    private readonly ISettingsService _settingsService;
    private readonly IPlaybackService _playbackService;

    private Timer? _rotationTimer;
    private readonly SynchronizationContext? _owner = SynchronizationContext.Current;
    private int _generation;
    private readonly SemaphoreSlim _rotationLock = new(1, 1);
    private readonly Random _random = new();
    private readonly List<string> _history = [];
    private bool _disposed;

    public PlaylistService(
        IWallpaperService wallpaperService,
        ILibraryService libraryService,
        IMonitorService monitorService,
        ISettingsService settingsService,
        IPlaybackService playbackService)
    {
        _wallpaperService = wallpaperService;
        _libraryService = libraryService;
        _monitorService = monitorService;
        _settingsService = settingsService;
        _playbackService = playbackService;
    }

    public void Start()
    {
        Start(triggerChangeOnStartup: true);
    }

    private void Start(bool triggerChangeOnStartup)
    {
        var config = _settingsService.Settings.Playlist;
        if (!config.Enabled)
        {
            Log.Debug("PlaylistService: Auto-rotation disabled");
            return;
        }

        int minutes = Math.Max(1, config.IntervalMinutes);
        var interval = TimeSpan.FromMinutes(minutes);

        _rotationTimer?.Dispose();
        int generation = ++_generation;
        _rotationTimer = new Timer(_ => QueueRotation(generation), null, interval, interval);

        Log.Information("PlaylistService started: Interval={Minutes}m, Source={Source}, Order={Order}",
            minutes, config.Source, config.Order);

        if (triggerChangeOnStartup && config.ChangeOnStartup)
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(3000);
                QueueRotation(generation);
            });
        }
    }

    public void Stop()
    {
        _generation++;
        _rotationTimer?.Dispose();
        _rotationTimer = null;
        Log.Debug("PlaylistService stopped");
    }

    // A pending timer or startup delay belongs to the profile that scheduled it.
    private void QueueRotation(int generation)
    {
        void Run(object? _)
        {
            if (!_disposed && generation == _generation) _ = OnTimerElapsedAsync();
        }
        if (_owner == null) Run(null);
        else _owner.Post(Run, null);
    }

    public void ResetForProfileChange()
    {
        Stop();
        _history.Clear();
    }

    public void UpdateSettings() => UpdateSettings(triggerChangeOnStartup: true);

    public void UpdateSettings(bool triggerChangeOnStartup)
    {
        Stop();
        Start(triggerChangeOnStartup);
    }

    private async Task OnTimerElapsedAsync()
    {
        var config = _settingsService.Settings.Playlist;
        if (!config.Enabled) return;

        if (config.SkipWhenPaused)
        {
            if (_playbackService.IsManuallyPaused)
            {
                Log.Debug("PlaylistService: Skip rotation — playback manually paused");
                return;
            }

            bool anyMonitorPaused = _playbackService.MonitorPauseStates.Values.Any(isPaused => isPaused);
            if (anyMonitorPaused)
            {
                Log.Debug("PlaylistService: Skip rotation — fullscreen game or pause rule active");
                return;
            }
        }

        await TriggerNextWallpaperAsync();
    }

    public event EventHandler? WallpaperChanged;

    public Task TriggerNextWallpaperAsync() => RotateAsync(false);
    public Task TriggerPreviousWallpaperAsync() => RotateAsync(true);
    // The shortcut draws from the whole library, regardless of the rotation source.
    public Task TriggerRandomWallpaperAsync() => RotateAsync(false, random: true);

    internal static int StepIndex(int index, int count, bool previous) =>
        previous ? (index <= 0 ? count - 1 : index - 1) : (index + 1) % count;

    private async Task RotateAsync(bool previous, bool random = false)
    {
        // A slow provider load must not allow timer ticks or hotkeys to start a
        // second rotation concurrently and overwrite the first assignment.
        if (!await _rotationLock.WaitAsync(0))
        {
            Log.Debug("PlaylistService: Rotation already in progress");
            return;
        }

        try
        {
            var config = _settingsService.Settings.Playlist;
            var allWallpapers = _libraryService.Wallpapers;

            if (allWallpapers.Count == 0)
            {
                Log.Debug("PlaylistService: Library is empty, cannot rotate");
                return;
            }

            List<WallpaperInfo> candidates;
            if (!random && config.Source == PlaylistSource.Collection)
            {
                var collection = !string.IsNullOrWhiteSpace(config.CollectionId)
                    ? _libraryService.GetCollectionById(config.CollectionId)
                    : null;
                candidates = collection?.WallpaperIds
                    .Select(_libraryService.GetById)
                    .OfType<WallpaperInfo>()
                    .ToList() ?? new List<WallpaperInfo>();

                if (candidates.Count == 0)
                {
                    Log.Warning("PlaylistService: Selected collection has no available wallpapers; skipping rotation");
                    return;
                }
            }
            else if (!random && config.Source == PlaylistSource.FavoritesOnly)
            {
                candidates = allWallpapers.Where(w => w.IsFavorite).ToList();
                if (candidates.Count == 0)
                {
                    candidates = allWallpapers.ToList();
                }
            }
            else
            {
                candidates = allWallpapers.ToList();
            }

            if (candidates.Count == 0) return;

            var primary = _monitorService.Monitors.FirstOrDefault(m => m.IsPrimary);
            var active = (primary == null ? null : _wallpaperService.GetActiveWallpaper(primary.DeviceId))
                ?? _wallpaperService.GetAllActiveWallpapers().FirstOrDefault();
            var index = candidates.FindIndex(w => w.Id == active?.Id);
            var nextWallpaper = candidates[StepIndex(index, candidates.Count, previous)];
            if (previous)
            {
                while (_history.Count > 0)
                {
                    string last = _history[^1];
                    _history.RemoveAt(_history.Count - 1);
                    if (last == active?.Id || candidates.Find(w => w.Id == last) is not { } match) continue;
                    nextWallpaper = match;
                    break;
                }
            }
            else
            {
                if ((random || config.Order == PlaylistOrder.Shuffle) && candidates.Count > 1)
                {
                    var eligible = candidates.Where(w => w.Id != active?.Id).ToArray();
                    if (eligible.Length > 0) nextWallpaper = eligible[_random.Next(eligible.Length)];
                }
                if (active != null && active.Id != nextWallpaper.Id)
                {
                    if (_history.Count == 32) _history.RemoveAt(0);
                    _history.Add(active.Id);
                }
            }
            Log.Information("PlaylistService: Rotating to wallpaper '{Name}' (Order={Order})",
                nextWallpaper.Name, random ? PlaylistOrder.Shuffle : config.Order);

            await _wallpaperService.SetWallpaperOnAllMonitorsAsync(nextWallpaper);
            _playbackService.PollNow();
            WallpaperChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "PlaylistService: Error rotating wallpaper");
        }
        finally
        {
            _rotationLock.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _rotationTimer?.Dispose();
        _rotationTimer = null;
    }
}
