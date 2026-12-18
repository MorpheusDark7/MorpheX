using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using MorpheX.Core.Models;
using MorpheX.Core.Providers;
using MorpheX.Core.Services;
using MorpheX.Services;
using static MorpheX.Smoke.PlaybackChecks;

namespace MorpheX.Smoke;

internal static class MemoryChecks
{
    private sealed class Displays : IMonitorService
    {
        public IReadOnlyList<MonitorInfo> Monitors { get; } =
        [
            new() { DeviceId = "left", Bounds = new(-10000, -8000, 1920, 1080), IsPrimary = true },
            new() { DeviceId = "right", Bounds = new(-8080, -8000, 1920, 1080) }
        ];
        public event EventHandler? MonitorsChanged { add { } remove { } }
        public void Refresh() { }
        public void Dispose() { }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryCounters
    {
        public uint Size, Faults;
        public nuint PeakWorkingSet, WorkingSet, PeakPaged, Paged, PeakNonPaged, NonPaged;
        public nuint Pagefile, PeakPagefile, PrivateBytes, PrivateWorkingSet;
        public ulong SharedCommit;
    }

    [DllImport("psapi.dll")]
    private static extern bool GetProcessMemoryInfo(IntPtr handle, ref MemoryCounters info, uint size);

    private static void Sample(string label)
    {
        using var process = Process.GetCurrentProcess();
        var counters = new MemoryCounters { Size = (uint)Marshal.SizeOf<MemoryCounters>() };
        if (!GetProcessMemoryInfo(process.Handle, ref counters, counters.Size))
            throw new InvalidOperationException("Cannot read process memory counters.");
        const int mib = 1024 * 1024;
        string resident = counters.PrivateWorkingSet > 0 ? (counters.PrivateWorkingSet / mib).ToString() : "n/a";
        Console.WriteLine($"{label,-24} {resident,5} private resident, {counters.PrivateBytes/mib,4} private commit, " +
            $"{counters.WorkingSet/mib,4} total resident, {GC.GetTotalMemory(false)/mib,3} managed MiB");
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference TrackPage(MainWindow shell) =>
        new(shell.CurrentPage ?? throw new InvalidOperationException("Library did not open."));

    public static void Run(int videos, bool useWindows)
    {
        var folder = Directory.CreateTempSubdirectory("MorpheX-Memory-");
        try
        {
            var app = StoreScreenshots.CreateShell(folder.FullName);
            app.SettingsService.Settings.Playback.HardwareAcceleration = useWindows;
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
            ThemeService.ApplyTheme("Dark");
            app.ProfileService = new ProfileService(app.SettingsService);
            using var widgets = app.WidgetService = new WidgetService(app.SettingsService.Settings.Widgets);
            Task.Run(() => app.LibraryService.LoadAsync()).GetAwaiter().GetResult();
            using var parent = new HwndSource(new HwndSourceParameters("Memory test")
            {
                PositionX = -10000, PositionY = -8000, Width = 3840, Height = 1080, WindowStyle = unchecked((int)0x80000000)
            });
            using var monitors = new Displays();
            var factory = new WallpaperProviderFactory();
            factory.Register(WallpaperType.Image, () => new ImageWallpaperProvider(), [".jpg"]);
            var players = new List<VideoWallpaperProvider>();
            factory.Register(WallpaperType.Video, () =>
            {
                var player = new VideoWallpaperProvider();
                players.Add(player);
                return player;
            }, [".mp4"]);
            using var service = app.WallpaperService = new WallpaperService(monitors, app.SettingsService, factory, app.LibraryService);
            AttachTestParent(service, parent);
            Wait(400);
            Sample("Empty before shell");
            var shell = new MainWindow
            {
                ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -8000, Top = -8000
            };
            shell.Show();
            shell.Left = shell.Top = -8000;
            Wait(700);
            var page = TrackPage(shell);
            Sample("Library visible");
            shell.Close();
            Wait(1600);
            Sample("Empty after close");
            Console.WriteLine($"Page still alive: {page.IsAlive}");
            foreach (var type in videos > 0 ? new[] { WallpaperType.Image, WallpaperType.Video } : new[] { WallpaperType.Image })
            {
                var samples = app.LibraryService.Wallpapers.Where(w => w.Type == type).Take(2).ToArray();
                int count = type == WallpaperType.Image ? 2 : videos;
                for (int i = 0; i < count; i++)
                {
                    var id = monitors.Monitors[i].DeviceId;
                    service.SetWallpaperAsync(id, samples[i], skipSave: true).GetAwaiter().GetResult();
                    if (service.GetActiveWallpaper(id) == null) throw new InvalidOperationException($"Missing {type} host.");
                }
                Wait(type == WallpaperType.Video ? 6000 : 1600);
                if (players.Any(player => player.PlaybackPosition <= TimeSpan.Zero))
                    throw new InvalidOperationException("Video playback did not start.");
                foreach (var player in players)
                {
                    Console.WriteLine($"Windows player {player.IsWindowsPlayer}, frames {player.RenderedFrames}, time {player.PlaybackPosition}");
                    if (player.IsWindowsPlayer != useWindows || (useWindows && player.RenderedFrames == 0))
                        throw new InvalidOperationException("The requested video renderer was not active.");
                }
                Sample($"{count} {type} active");
                if (type == WallpaperType.Video)
                {
                    service.PauseAll();
                    Wait(600);
                    Sample("Paused video");
                }
                service.ClearActiveWallpapersAsync().GetAwaiter().GetResult();
                players.Clear();
                Wait(1600);
                Sample($"After clearing {type}");
                if (type == WallpaperType.Video)
                {
                    Wait(5000);
                    Sample("After cooldown");
                }
            }
            shell.AllowClose();
            shell.Close();
            app.MonitorService.Dispose();
        }
        finally { folder.Delete(true); }
    }
}
