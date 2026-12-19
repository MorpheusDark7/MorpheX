using Windows.Media.Control;
using System.IO;

namespace MorpheX.Services;

/// <summary>
/// Reads current playing audio/media from Windows (Spotify, YouTube, Chrome, Edge, VLC, etc.)
/// and controls playback via Windows GlobalSystemMediaTransportControlsSessionManager.
/// </summary>
public sealed class SystemMediaManager
{
    private GlobalSystemMediaTransportControlsSessionManager? _sessionManager;
    private Task? _initialization;
    private GlobalSystemMediaTransportControlsSession? _displayed;
    public bool CanToggle { get; private set; }
    public bool CanGoNext { get; private set; }
    public bool CanGoBack { get; private set; }

    public async Task InitializeAsync()
    {
        if (_sessionManager != null) return;
        _initialization ??= ConnectAsync();
        try { await _initialization; }
        finally { _initialization = null; }
    }

    private async Task ConnectAsync()
    {
        try
        {
            _sessionManager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        }
        catch
        {
            _sessionManager = null;
        }
    }

    private string? _lastTrack;
    public System.Windows.Media.Imaging.BitmapImage? Artwork { get; private set; }
    public double? Progress { get; private set; }

    private async Task ReadDetails(GlobalSystemMediaTransportControlsSession session,
        Windows.Storage.Streams.IRandomAccessStreamReference? thumbnail, string track, bool playing)
    {
        Progress = null;
        try
        {
            var timeline = session.GetTimelineProperties();
            double length = (timeline.EndTime - timeline.StartTime).TotalSeconds;
            if (length > 0)
            {
                double position = (timeline.Position - timeline.StartTime).TotalSeconds;
                if (playing) position += Math.Max(0, (DateTimeOffset.Now - timeline.LastUpdatedTime).TotalSeconds);
                Progress = Math.Clamp(position / length, 0, 1);
            }
        }
        catch { /* Live streams can omit the timeline. */ }
        if (_lastTrack == track) return;
        _lastTrack = track;
        Artwork = null;
        if (thumbnail == null) return;
        try
        {
            using var stream = await thumbnail.OpenReadAsync();
            if (stream.Size > 12 * 1024 * 1024) return;
            using var input = stream.AsStreamForRead();
            var image = new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            image.StreamSource = input;
            image.DecodePixelWidth = 80;
            image.EndInit();
            image.Freeze();
            Artwork = image;
        }
        catch { /* Artwork is optional. Playback controls still work without it. */ }
    }

    public async Task<(string Title, string Artist, bool IsPlaying)> GetCurrentMediaInfoAsync()
    {
        try
        {
            if (_sessionManager == null)
            {
                await InitializeAsync();
            }

            var session = _sessionManager?.GetCurrentSession();
            if (session == null || session.GetPlaybackInfo()?.PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            {
                var sessions = _sessionManager?.GetSessions();
                session = sessions?.FirstOrDefault(s => s.GetPlaybackInfo()?.PlaybackStatus ==
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) ?? session ?? sessions?.FirstOrDefault();
            }
            if (session != null)
            {
                GlobalSystemMediaTransportControlsSessionMediaProperties? mediaProps = null;
                try { mediaProps = await session.TryGetMediaPropertiesAsync(); }
                catch (Exception) { /* Some players expose commands without metadata. */ }
                var playbackInfo = session.GetPlaybackInfo();

                bool isPlaying = playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                _displayed = session;
                var controls = playbackInfo?.Controls;
                CanGoBack = controls?.IsPreviousEnabled == true;
                CanGoNext = controls?.IsNextEnabled == true;
                CanToggle = controls != null && (controls.IsPlayPauseToggleEnabled ||
                    (isPlaying ? controls.IsPauseEnabled : controls.IsPlayEnabled));
                string title = mediaProps?.Title ?? "";
                string artist = mediaProps?.Artist ?? "";

                if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist))
                {
                    title = session.SourceAppUserModelId ?? "System Media";
                }

                await ReadDetails(session, mediaProps?.Thumbnail, session.SourceAppUserModelId + "\n" + title + "\n" + artist, isPlaying);
                return (title, artist, isPlaying);
            }
        }
        catch
        {
            // If session invalidated, allow re-initialization on next cycle
            _sessionManager = null;

        }

        _displayed = null;
        CanGoBack = CanGoNext = CanToggle = false;
        _lastTrack = null;
        Artwork = null;
        Progress = null;
        return ("", "", false);
    }

    // Control the session named on the widget, even if Windows just changed focus.
    public Task<bool> TogglePlayPauseAsync() => SendAsync(async session =>
    {
        var info = session.GetPlaybackInfo();
        if (info == null) return false;
        var controls = info.Controls;
        bool playing = info.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        if (playing && controls.IsPauseEnabled) return await session.TryPauseAsync();
        if (!playing && controls.IsPlayEnabled) return await session.TryPlayAsync();
        return controls.IsPlayPauseToggleEnabled && await session.TryTogglePlayPauseAsync();
    });

    public Task<bool> NextTrackAsync() => SendAsync(async session => await session.TrySkipNextAsync());
    public Task<bool> PreviousTrackAsync() => SendAsync(async session => await session.TrySkipPreviousAsync());

    private async Task<bool> SendAsync(Func<GlobalSystemMediaTransportControlsSession, Task<bool>> command)
    {
        try { return _displayed != null && await command(_displayed); }
        catch (Exception)
        {
            _displayed = null;
            _sessionManager = null;
            return false;
        }
    }
}
