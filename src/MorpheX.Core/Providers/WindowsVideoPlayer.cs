using System.Runtime.InteropServices;
using MorpheX.Core.Desktop;
using MorpheX.Core.Models;
using Serilog;
using static MorpheX.Core.Providers.MediaEngineInterop;

namespace MorpheX.Core.Providers;

internal sealed class WindowsVideoPlayer : IDisposable
{
    private readonly SynchronizationContext _owner;
    private readonly Action<WindowsVideoPlayer, Exception> _failed;
    private IEngine? _engine;
    private bool _started;
    private bool _ready;
    private bool _paused;
    private int _width, _height;
    private ScalingMode _mode;
    private double _seek;
    private double _rate = 1;
    private float _volume = -1;
    private CancellationTokenSource? _deadline;
    private IntPtr _curtain;
    private bool _fading;

    // Never invoke playback or teardown from the Media Foundation callback.
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    private sealed class Events(WindowsVideoPlayer player) : IMediaEngineNotify
    {
        public int EventNotify(uint code, nuint parameter, uint detail)
        {
            // Error, loaded metadata, playing, format change, first frame ready.
            if (code is 5 or 10 or 13 or 1000 or 1009)
            {
                try { player._owner.Post(_ => player.Handle(code, detail), null); }
                catch (InvalidOperationException) { } // Dispatcher has closed.
            }
            return 0;
        }
    }

    public WindowsVideoPlayer(SynchronizationContext owner, Action<WindowsVideoPlayer, Exception> failed)
    {
        _owner = owner;
        _failed = failed;
    }

    public void Open(string path, IntPtr host, int width, int height, ScalingMode mode, TimeSpan start, bool fade)
    {
        _seek = start.TotalSeconds;
        Resize(mode, width, height);
        Marshal.ThrowExceptionForHR(MFStartup());
        _started = true;
        Marshal.ThrowExceptionForHR(MFCreateAttributes(out var attributes, 2));
        try
        {
            attributes.SetUInt64(PlaybackWindow, (ulong)host);
            attributes.SetUnknown(Callback, new Events(this));
            var factory = (IFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(FactoryId, true)!)!;
            try
            {
                factory.CreateInstance(0, attributes, out var instance);
                _engine = (IEngine)instance;
            }
            finally { Marshal.ReleaseComObject(factory); }
        }
        finally { Marshal.ReleaseComObject(attributes); }

        _engine.SetMuted(true); // The wallpaper service applies per-display audio after load.
        _engine.SetLoop(true);
        _engine.SetSource(new Uri(Path.GetFullPath(path)).AbsoluteUri);
        if (fade && SystemParametersInfo(0x1042, 0, out int animations, 0) && animations != 0)
        {
            // A temporary black child fades away once playback starts. The video
            // HWND stays opaque, so playback needs no permanent layered surface.
            const uint blackRectangle = 4;
            _curtain = NativeMethods.CreateWindowEx(NativeMethods.WS_EX_LAYERED |
                NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TRANSPARENT,
                "STATIC", "", NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | blackRectangle,
                0, 0, width, height, host, IntPtr.Zero, NativeMethods.GetModuleHandle(null), IntPtr.Zero);
            if (_curtain != IntPtr.Zero)
                NativeMethods.SetLayeredWindowAttributes(_curtain, 0, 255, NativeMethods.LWA_ALPHA);
        }
        _engine.Play();
        WatchStartup();
    }

    // SPI_GETCLIENTAREAANIMATION
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    private static extern bool SystemParametersInfo(uint action, uint param, out int enabled, uint flags);

    private void WatchStartup()
    {
        _deadline?.Cancel();
        _deadline?.Dispose();
        _deadline = new CancellationTokenSource();
        _ = CheckStartupAsync(_deadline.Token);
    }

    private async Task CheckStartupAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(8000, token);
            if (!token.IsCancellationRequested && !_paused && _engine != null && (!_ready || !_hasFrame))
                _failed(this, new TimeoutException("Windows video playback did not start."));
        }
        catch (OperationCanceledException) { }
    }

    private bool _hasFrame;

    private async Task FadeAsync()
    {
        _fading = true;
        for (int step = 9; step > 0 && _curtain != IntPtr.Zero; step--)
        {
            NativeMethods.SetLayeredWindowAttributes(_curtain, 0, (byte)(step * 25), NativeMethods.LWA_ALPHA);
            await Task.Delay(50);
        }
        RemoveCurtain();
    }

    private void RemoveCurtain()
    {
        if (_curtain != IntPtr.Zero) NativeMethods.DestroyWindow(_curtain);
        _curtain = IntPtr.Zero;
    }

    private void Handle(uint code, uint detail)
    {
        if (_engine == null) return;
        try
        {
            if (code == 5) throw new COMException("Windows video error", (int)detail);
            if (code is 13 or 1009)
            {
                if (code == 13) SetVolume(_volume);
                _hasFrame = true;
                if (!_fading && _curtain != IntPtr.Zero) _ = FadeAsync();
                if (_ready) return;
            }
            if (_engine.GetReadyState() < 1) return;
            if (!_ready)
            {
                _ready = true;
                if (_seek > 0 && _seek < _engine.GetDuration()) _engine.SetCurrentTime(_seek);
                if (_rate != 1) _engine.SetPlaybackRate(_rate);
            }
            Resize(_mode, _width, _height);
        }
        catch (Exception ex) { _failed(this, ex); }
    }

    public TimeSpan Position
    {
        get
        {
            try
            {
                double value = _engine?.GetCurrentTime() ?? 0;
                if (double.IsFinite(value) && value > 0 && value < TimeSpan.MaxValue.TotalSeconds)
                    return TimeSpan.FromSeconds(value);
            }
            catch (COMException) { }
            return TimeSpan.Zero;
        }
    }

    internal uint RenderedFrames()
    {
        if (_engine == null) return 0;
        _engine.GetStatistics(0, out var count);
        try { return count.Value; }
        finally { PropVariantClear(ref count); }
    }

    public void Pause()
    {
        RemoveCurtain();
        _paused = true;
        _engine?.Pause();
    }

    public void Resume(bool restart)
    {
        _paused = false;
        if (restart)
        {
            _seek = 0;
            if (_ready) _engine?.SetCurrentTime(0);
        }
        _engine?.Play();
        if (!_hasFrame || !_ready) WatchStartup();
    }

    public void SetRate(double rate)
    {
        if (_rate == rate) return;
        _rate = rate;
        if (_ready) _engine?.SetPlaybackRate(rate);
    }

    internal double OutputVolume => _engine?.GetMuted() == 0 ? _engine.GetVolume() : -1;

    public void SetVolume(float volume)
    {
        _volume = volume;
        if (volume >= 0) _engine?.SetVolume(Math.Clamp(volume, 0, 1));
        _engine?.SetMuted(volume < 0);
    }

    internal static (Source, Destination) Layout(ScalingMode mode, int width, int height, double aspect)
    {
        var src = new Source { Right = 1, Bottom = 1 };
        var dst = new Destination { Right = width, Bottom = height };
        double ratio = width / (height * aspect);
        if (mode == ScalingMode.Fill)
        {
            if (ratio < 1) { src.Left = (float)((1 - ratio) / 2); src.Right = 1 - src.Left; }
            else { src.Top = (float)((1 - 1 / ratio) / 2); src.Bottom = 1 - src.Top; }
        }
        else if (mode == ScalingMode.Fit)
        {
            if (ratio < 1) { dst.Top = (int)(height * (1 - ratio) / 2); dst.Bottom -= dst.Top; }
            else { dst.Left = (int)(width * (1 - 1 / ratio) / 2); dst.Right -= dst.Left; }
        }
        return (src, dst);
    }

    public void Resize(ScalingMode mode, int width, int height)
    {
        _mode = mode;
        _width = width;
        _height = height;
        if (!_ready || _engine == null || width <= 0 || height <= 0) return;
        _engine.GetVideoAspectRatio(out uint x, out uint y);
        if (x == 0 || y == 0) _engine.GetNativeVideoSize(out x, out y);
        if (x == 0 || y == 0) throw new InvalidDataException("No video track.");
        var (source, destination) = Layout(mode, width, height, x / (double)y);
        _engine.UpdateVideoStream(source, destination, 0xff000000);
    }

    public void Dispose()
    {
        RemoveCurtain();
        _deadline?.Cancel();
        _deadline?.Dispose();
        _deadline = null;
        var engine = _engine;
        _engine = null;
        if (engine != null)
        {
            try { engine.Shutdown(); }
            catch (COMException ex) { Log.Debug(ex, "Windows video already stopped"); }
            finally { Marshal.ReleaseComObject(engine); }
        }
        if (_started) MFShutdown();
        _started = false;
    }
}
