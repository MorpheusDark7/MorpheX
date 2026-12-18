using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Interop;
using System.Windows.Threading;
using MorpheX.Core.Desktop;
using MorpheX.Core.Detection;
using MorpheX.Core.Models;
using MorpheX.Core.Providers;
using MorpheX.Core.Services;

namespace MorpheX.Smoke;

internal static class PlaybackChecks
{
    private sealed class Displays : IMonitorService
    {
        public IReadOnlyList<MonitorInfo> Monitors { get; } =
        [
            new() { DeviceId = "left", Bounds = new(-8000, -6000, 640, 360), IsPrimary = true },
            new() { DeviceId = "right", Bounds = new(-7360, -6000, 640, 360) }
        ];
        public event EventHandler? MonitorsChanged { add { } remove { } }
        public void Refresh() { }
        public void Dispose() { }
    }

    internal static void Wait(int milliseconds)
    {
        var watch = Stopwatch.StartNew();
        do
        {
            Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Thread.Sleep(12);
        } while (watch.ElapsedMilliseconds < milliseconds);
    }

    private static void Measure(string step)
    {
        using var process = Process.GetCurrentProcess();
        Console.WriteLine($"{step}: {process.PrivateMemorySize64 / 1048576} MiB private, {process.WorkingSet64 / 1048576} MiB resident");
    }

    internal static void AttachTestParent(WallpaperService service, HwndSource parent)
    {
        // Bind to the offscreen parent before playback. Never initialize Explorer.
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var worker = (WorkerWInterop)typeof(WallpaperService).GetField("_workerW", flags)!.GetValue(service)!;
        typeof(WorkerWInterop).GetField("_workerWHandle", flags)!.SetValue(worker, parent.Handle);
        if (!worker.IsAttached) throw new InvalidOperationException("Missing isolated wallpaper parent.");
    }

    public static void Run()
    {
        List<System.Drawing.Rectangle> uncovered = [new(-1920, 0, 1920, 1080)];
        FullscreenDetector.SubtractWindow(uncovered, new(-1920, 0, 960, 1080));
        FullscreenDetector.SubtractWindow(uncovered, new(-959, 0, 960, 1080));
        if (uncovered.Count != 1 || uncovered[0].Width != 1)
            throw new InvalidOperationException("A visible gap was treated as covered.");
        FullscreenDetector.SubtractWindow(uncovered, new(-960, 0, 960, 1080));
        if (uncovered.Count != 0) throw new InvalidOperationException("Snapped windows did not cover a display.");
        var folder = Directory.CreateTempSubdirectory("MorpheX-Playback-");
        try
        {
            using var parent = new HwndSource(new HwndSourceParameters("Isolated video test")
            {
                PositionX = -8000, PositionY = -6000, Width = 1280, Height = 360, WindowStyle = unchecked((int)0x80000000)
            });
            using var monitors = new Displays();
            var settings = new SettingsService(folder.FullName);
            settings.Settings.Performance.PauseOnBattery = false;
            settings.Settings.Performance.PauseRule = PauseRule.Never;
            settings.Settings.Playback.FadeInOnLoad = false;
            var factory = new WallpaperProviderFactory();
            var players = new List<VideoWallpaperProvider>();
            factory.Register(WallpaperType.Video, () =>
            {
                var player = new VideoWallpaperProvider();
                players.Add(player);
                return player;
            }, [".mp4"]);
            using var service = new WallpaperService(monitors, settings, factory);
            AttachTestParent(service, parent);
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            using var playback = new PlaybackService(service, monitors, settings);
            var items = new[] { "golden-hour", "silk-current" }.Select(name => new WallpaperInfo
            {
                Name = name, Type = WallpaperType.Video,
                SourcePath = Path.Combine(AppContext.BaseDirectory, "Assets", "DefaultWallpapers", name + ".mp4")
            }).ToArray();
            foreach (bool hardware in new[] { true, false })
            {
                Console.WriteLine($"Hardware acceleration {hardware}");
                settings.Settings.Playback.HardwareAcceleration = hardware;
                players.Clear();
                for (int i = 0; i < items.Length; i++)
                    service.SetWallpaperAsync(monitors.Monitors[i].DeviceId, items[i], skipSave: true).GetAwaiter().GetResult();
                Wait(11700);
                if (players.Count != 2 || players.Any(p => p.PlaybackPosition <= TimeSpan.Zero || p.HardwareAccelerationEnabled != hardware))
                    throw new InvalidOperationException("Both videos must advance through a loop.");
                Measure("Playing");
                playback.Pause();
                Wait(700);
                playback.PollNow();
                Wait(50);
                if (players.Any(p => p.State != WallpaperState.Paused)) throw new InvalidOperationException("Short pause unloaded a player.");
                Measure("Paused");
                var since = (Dictionary<string, DateTime>)typeof(PlaybackService).GetField("_pausedSince", flags)!.GetValue(playback)!;
                since["left"] = DateTime.UtcNow.AddHours(-2);
                playback.PollNow();
                Wait(250);
                if (players.Any(p => p.State != WallpaperState.Paused))
                    throw new InvalidOperationException("The default must retain the paused video indefinitely.");
                settings.Settings.Performance.UnloadPausedAfter = UnloadDelay.ThirtySeconds;
                playback.PollNow();
                Wait(250);
                if (players[0].State != WallpaperState.Unloaded || players[1].State != WallpaperState.Paused)
                    throw new InvalidOperationException("The delay did not isolate the two displays.");
                since["right"] = DateTime.UtcNow.AddMinutes(-2);
                playback.PollNow();
                Wait(800);
                if (players.Any(p => p.State != WallpaperState.Unloaded)) throw new InvalidOperationException("Video memory was not released.");
                Measure("Unloaded");
                settings.Settings.Performance.UnloadPausedAfter = UnloadDelay.Never;
                var positions = players.Select(p => p.PlaybackPosition).ToArray();
                playback.Resume();
                Wait(1400);
                if (players.Where((p, i) => p.State != WallpaperState.Playing || p.PlaybackPosition <= positions[i]).Any())
                    throw new InvalidOperationException("A resumed video lost its position.");
                Measure("Resumed");
                service.ClearActiveWallpapersAsync().GetAwaiter().GetResult();
                if (service.GetAllActiveWallpapers().Count != 0 || players.Any(p => p.State != WallpaperState.Unloaded))
                    throw new InvalidOperationException("Empty scene retained a player.");
            }
        }
        finally { folder.Delete(true); }
    }
}
