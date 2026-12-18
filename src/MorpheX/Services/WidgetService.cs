using Microsoft.Win32;
using MorpheX.Core.Configuration;
using MorpheX.Widgets;
using Serilog;
using System.Windows;
using Application = System.Windows.Application;

namespace MorpheX.Services;

public sealed class WidgetService : IDisposable
{
    private readonly WidgetSettings _settings;
    private readonly List<WidgetFrame> _frames = [];
    private bool _hidden, _disposed;
    public bool Editing { get; private set; }
    internal IReadOnlyList<WidgetFrame> Frames => _frames;

    public WidgetService(WidgetSettings settings)
    {
        _settings = settings;
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.SessionLogon)
            Application.Current?.Dispatcher.InvokeAsync(async () => { await Task.Delay(500); RepositionAll(); });
    }

    internal WidgetFrame? Find(WidgetKind kind, WidgetSettings options) =>
        _frames.Find(f => f.Kind == kind && f.Options == options);

    internal WeatherWidget? WeatherFor(WidgetSettings options) =>
        Find(WidgetKind.Weather, options)?.Window as WeatherWidget;

    public void ToggleAllWidgets() => Application.Current.Dispatcher.InvokeAsync(() =>
    {
        _hidden = !_hidden;
        if (_hidden) CloseAll();
        else ApplySettings();
    });

    internal void CloseForProfileChange()
    {
        Editing = _hidden = false;
        CloseAll();
        _undo.Clear();
        _redo.Clear();
    }

    private void CloseAll()
    {
        foreach (var frame in _frames.ToArray()) frame.Window.Close();
    }

    public void SetEditing(bool editing)
    {
        Editing = editing;
        foreach (var f in _frames) f.Sync();
    }

    public void RefreshLockState()
    {
        foreach (var f in _frames)
        {
            f.Options.WidgetsLocked = _settings.WidgetsLocked;
            f.Sync();
        }
    }

    public void RefreshTheme() => Application.Current?.Dispatcher.InvokeAsync(() =>
    {
        foreach (var f in _frames)
        {
            f.Options.WidgetTheme = _settings.WidgetTheme;
            f.Refresh();
        }
    });

    public void RepositionAll() => Application.Current?.Dispatcher.Invoke(() =>
    {
        foreach (var f in _frames) f.RestorePosition();
    });

    internal void ConfigureMetrics()
    {
        if (Application.Current is not App app) return;
        var metrics = _frames.Where(f => f.Kind == WidgetKind.SystemMonitor);
        app.SystemMetricsService.Configure(metrics.Any(f => f.Options.SysMonShowGpu), metrics.Any(f => f.Options.SysMonShowDisk));
    }

    internal void ReloadWidget(Window window)
    {
        window.Close();
        ApplySettings();
    }

    public void ApplySettings()
    {
        if (_disposed) return;
        if (!Application.Current.Dispatcher.CheckAccess())
        {
            Application.Current.Dispatcher.Invoke(ApplySettings);
            return;
        }
        if (_hidden) return;
        foreach (var f in _frames.ToArray())
            if (!f.Options.Enabled(f.Kind) || (f.Options != _settings &&
                !_settings.Copies.Any(c => c.Kind == f.Kind && c.Options == f.Options)))
                f.Window.Close();

        foreach (var kind in Enum.GetValues<WidgetKind>())
            Open(kind, _settings);
        foreach (var copy in _settings.Copies)
            Open(copy.Kind, copy.Options);
    }

    private void Open(WidgetKind kind, WidgetSettings options)
    {
        if (!options.Enabled(kind) || Find(kind, options) != null) return;
        Window? window = null;
        try
        {
            options.WidgetsLocked = _settings.WidgetsLocked;
            options.WidgetTheme = _settings.WidgetTheme;
            var (x, y) = options.Position(kind);
            window = kind switch
            {
                WidgetKind.Clock => new ClockWidget(options),
                WidgetKind.Day => new DayWidget(options),
                WidgetKind.Calendar => new CalendarWidget(options),
                WidgetKind.Notes => new NotesWidget(options),
                WidgetKind.Quote => new QuoteWidget(options),
                WidgetKind.Media => new MediaWidget(options),
                WidgetKind.Weather => new WeatherWidget(options),
                WidgetKind.SystemMonitor => new SystemMonitorWidget(options),
                _ => new UtilityWidget(kind, options)
            };
            var frame = new WidgetFrame(this, window, options, kind);
            _frames.Add(frame);
            window.Closed += (_, _) =>
            {
                _frames.Remove(frame);
                if (kind == WidgetKind.SystemMonitor) ConfigureMetrics();
                if (kind == WidgetKind.SystemMonitor && !_frames.Any(f => f.Kind == kind) &&
                    Application.Current is App app) app.SystemMetricsService.Stop();
            };
            WidgetWindowHelper.SetupWidgetWindow(window);
            frame.Sync();
            window.Show();
            options.Move(kind, x, y);
            frame.RestorePosition();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to show {Kind}", kind);
            window?.Close();
        }
    }

    // History contains geometry only. Never roll back note text, timer state or a profile.
    private readonly List<Placement[]> _undo = [], _redo = [];
    private record Placement(WidgetSettings Options, WidgetKind Kind, double X, double Y,
        double Scale, double Width, double Height);

    private Placement[] Capture() => _frames.Select(f => new Placement(f.Options, f.Kind,
        f.Window.Left, f.Window.Top, f.Design.Scale, f.Window.ActualWidth, f.Window.ActualHeight)).ToArray();

    internal void BeginMove()
    {
        if (_undo.Count == 24) _undo.RemoveAt(0);
        _undo.Add(Capture());
        _redo.Clear();
    }

    internal void Undo(bool redo)
    {
        var from = redo ? _redo : _undo;
        if (from.Count == 0) return;
        (redo ? _undo : _redo).Add(Capture());
        foreach (var p in from[^1])
        {
            if (Find(p.Kind, p.Options) is not { } frame) continue;
            frame.Design.Scale = p.Scale;
            if (frame.Resizable) { frame.Window.Width = p.Width; frame.Window.Height = p.Height; }
            p.Options.Move(p.Kind, p.X, p.Y);
            frame.Sync();
            frame.RestorePosition();
        }
        from.RemoveAt(from.Count - 1);
        if (_frames.Count != 0) WidgetWindowHelper.ScheduleWidgetPositionSave(_frames[0].Window);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        Application.Current?.Dispatcher.Invoke(CloseAll);
    }
}
