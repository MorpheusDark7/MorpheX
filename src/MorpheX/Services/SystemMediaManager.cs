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
    private bool _initialized;

    public async Task InitializeAsync()
    {
        if (_initialized) return;
        _initialized = true;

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
            if (session != null)
            {
                var mediaProps = await session.TryGetMediaPropertiesAsync();
                var playbackInfo = session.GetPlaybackInfo();

                bool isPlaying = playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                string title = mediaProps?.Title ?? "";
                string artist = mediaProps?.Artist ?? "";

                if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(artist))
                {
                    title = session.SourceAppUserModelId ?? "System Media";
                }

                await ReadDetails(session, mediaProps?.Thumbnail, title + "\n" + artist, isPlaying);
                return (title, artist, isPlaying);
            }
        }
        catch
        {
            // If session invalidated, allow re-initialization on next cycle
            _sessionManager = null;
            _initialized = false;
        }

        _lastTrack = null;
        Artwork = null;
        Progress = null;
        return ("", "", false);
    }

    public async Task TogglePlayPauseAsync()
    {
        try
        {
            var session = _sessionManager?.GetCurrentSession();
            if (session != null)
            {
                var info = session.GetPlaybackInfo();
                if (info?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                {
                    await session.TryPauseAsync();
                }
                else
                {
                    await session.TryPlayAsync();
                }
            }
        }
        catch { }
    }

    public async Task NextTrackAsync()
    {
        try
        {
            var session = _sessionManager?.GetCurrentSession();
            if (session != null)
            {
                await session.TrySkipNextAsync();
            }
        }
        catch { }
    }

    public async Task PreviousTrackAsync()
    {
        try
        {
            var session = _sessionManager?.GetCurrentSession();
            if (session != null)
            {
                await session.TrySkipPreviousAsync();
            }
        }
        catch { }
    }
}
