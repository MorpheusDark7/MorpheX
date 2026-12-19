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

    public static void Run(string? audioVideo = null)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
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
            using var defer = settings.DeferSavesForProfileTransition();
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
            settings.Settings.Performance.PauseOnEnergySaver = false;
            if (settings.Settings.Audio.MuteOnOtherAudio)
                throw new InvalidOperationException("Automatic mute must be opt-in for new profiles.");
            settings.Settings.Audio.MuteOnOtherAudio = true;
            uint otherAudio = 0;
            using var playback = new PlaybackService(service, monitors, settings, () => otherAudio,
                monitor => monitor.DeviceId == "left" ? "Example.exe" : null);
            var items = new[] { "golden-hour", "silk-current" }.Select(name => new WallpaperInfo
            {
                Name = name, Type = WallpaperType.Video,
                SourcePath = Path.Combine(AppContext.BaseDirectory, "Assets", "DefaultWallpapers", name + ".mp4")
            }).ToArray();
            if (audioVideo != null)
            {
                items[0].SourcePath = items[1].SourcePath = Path.GetFullPath(audioVideo);
                settings.Settings.Audio.Volume = 3;
            }
            foreach (var hardware in new[] { true, false })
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
                foreach (var player in players)
                {
                    if (player.IsWindowsPlayer != (hardware))
                        throw new InvalidOperationException("Unexpected video renderer.");
                    if (!player.IsWindowsPlayer) continue;
                    Console.WriteLine($"Windows rendered {player.RenderedFrames} frames.");
                    if (player.RenderedFrames == 0) throw new InvalidOperationException("No video frames rendered.");
                    foreach (var mode in new[] { ScalingMode.Fit, ScalingMode.Stretch, ScalingMode.Fill })
                        player.ApplyScaling(mode, 640, 360);
                    player.SetVolume(.25f);
                    player.SetVolume(-1);
                    player.SetPlaybackRate(.75f);
                    player.SetPlaybackRate(1);
                }
                service.SetMonitorMuted("left", false);
                if (players.Any(p => p.AudioEnabled)) throw new InvalidOperationException("A display bypassed master mute.");
                service.SetAudioEnabledAsync(true).GetAwaiter().GetResult();
                Wait(350);
                if (!settings.Settings.Audio.Enabled || !players[0].AudioEnabled)
                    throw new InvalidOperationException("Display control did not enable audio.");
                service.SetMonitorMuted("right", true);
                service.SetMonitorVolume("left", 3);
                players[0].Pause();
                players[0].Resume();
                service.SetMonitorVolume("left", 5);
                Wait(950);
                if (players[1].AudioEnabled || service.GetMonitorVolume("left") != 5)
                    throw new InvalidOperationException("Display controls lost independent mute or volume.");
                service.SetAudioEnabledAsync(false).GetAwaiter().GetResult();
                if (players.Any(p => p.AudioEnabled)) throw new InvalidOperationException("Master mute missed a player.");
                service.SetAudioEnabledAsync(true).GetAwaiter().GetResult();
                if (!players[0].AudioEnabled || players[1].AudioEnabled) throw new InvalidOperationException("Lost individual mute.");
                if (audioVideo != null)
                {
                    Wait(300);
                    if (players[1].OutputVolume > 0 || Math.Abs(players[0].OutputVolume - .05) > .005)
                        throw new InvalidOperationException($"Native mute crossed displays ({players[0].OutputVolume}, {players[1].OutputVolume}).");
                }
                service.SetMonitorMuted("right", false);
                service.SetMonitorVolume("right", 2);
                settings.Settings.Audio.Volume = 4;
                service.ReapplyAudio();
                Wait(200);
                if (audioVideo != null && Math.Abs(players[1].OutputVolume - .02) > .006)
                    throw new InvalidOperationException("Default volume overrode an independent display.");
                service.SetMonitorVolume("right", null);
                Wait(200);
                if (service.GetMonitorVolume("right") != 4 || audioVideo != null && Math.Abs(players[1].OutputVolume - .04) > .006)
                    throw new InvalidOperationException("Display did not follow the default volume.");
                if (audioVideo != null)
                {
                    Console.WriteLine($"Audio output level {players[0].OutputVolume}");
                    if (Math.Abs(players[0].OutputVolume - .05) > .005)
                        throw new InvalidOperationException("Playback engine volume does not match the slider.");
                }
                settings.Settings.Performance.AppRules["example.exe"] = AppPlaybackAction.Pause;
                playback.PollNow();
                Wait(250);
                if (players[0].State != WallpaperState.Paused || players[1].State != WallpaperState.Playing)
                    throw new InvalidOperationException("Foreground rule leaked across displays.");
                settings.Settings.Performance.AppRules["example.exe"] = AppPlaybackAction.Mute;
                playback.PollNow();
                Wait(250);
                if (players[0].AudioEnabled || !players[1].AudioEnabled || service.IsMonitorMuted("left"))
                    throw new InvalidOperationException("Temporary mute changed user preferences.");
                settings.Settings.Performance.AppRules.Clear();
                otherAudio = 42;
                playback.PollNow();
                Wait(250);
                if (players.Any(p => !p.AudioEnabled)) throw new InvalidOperationException("Brief notification muted wallpaper.");
                Wait(800);
                playback.PollNow();
                Wait(250);
                if (players.Any(p => p.AudioEnabled)) throw new InvalidOperationException("Auto mute failed.");
                otherAudio = 0;
                playback.PollNow();
                Wait(250);
                if (players.Any(p => p.AudioEnabled)) throw new InvalidOperationException("Short gap in speech unmuted wallpaper.");
                settings.Settings.Audio.MuteOnOtherAudio = false;
                playback.PollNow();
                Wait(250);
                if (players.Any(p => !p.AudioEnabled)) throw new InvalidOperationException("Audio did not return.");
                settings.Settings.Audio.Enabled = false;
                settings.Settings.Audio.MuteOnOtherAudio = true;
                service.ReapplyAudio();
                playback.Pause();
                Wait(700);
                playback.PollNow();
                Wait(50);
                if (players.Any(p => p.State != WallpaperState.Paused)) throw new InvalidOperationException("Short pause unloaded a player.");
                Measure("Paused");
                playback.SetDisplayOff(true);
                playback.SetSessionLocked(true);
                playback.Resume();
                playback.SetDisplayOff(false);
                Wait(250);
                if (players.Any(p => p.State != WallpaperState.Paused))
                    throw new InvalidOperationException("A locked session lost its paused frame.");
                var positions = players.Select(p => p.PlaybackPosition).ToArray();
                playback.SetSessionLocked(false);
                Wait(1400);
                if (players.Where((p, i) => p.State != WallpaperState.Playing || p.PlaybackPosition <= positions[i]).Any())
                    throw new InvalidOperationException("A resumed video lost its position.");
                Measure("Resumed");
                if (hardware)
                {
                    if (players.Any(p => !p.IsWindowsPlayer || p.RenderedFrames == 0))
                        throw new InvalidOperationException("Windows playback failed after resume.");
                    players[0].SetVlcAdjust(.8f, 1, 1, 0);
                    var switching = Stopwatch.StartNew();
                    while (switching.ElapsedMilliseconds < 8000 &&
                           (players[0].IsWindowsPlayer || players[0].PlaybackPosition <= TimeSpan.Zero)) Wait(100);
                    if (players[0].IsWindowsPlayer || !players[1].IsWindowsPlayer ||
                        players[0].PlaybackPosition <= TimeSpan.Zero)
                        throw new InvalidOperationException("Effects did not switch just one display to VLC.");
                }
                service.ClearActiveWallpapersAsync().GetAwaiter().GetResult();
                if (service.GetAllActiveWallpapers().Count != 0 || players.Any(p => p.State != WallpaperState.Unloaded))
                    throw new InvalidOperationException("Empty scene retained a player.");
            }
            settings.Settings.Playback.HardwareAcceleration = true;
            settings.Settings.Display.PlacementMode = "Duplicate";
            settings.Settings.MonitorAssignments["right"].AudioMuted = null;
            service.SetAudioEnabledAsync(true).GetAwaiter().GetResult();
            players.Clear();
            service.SetWallpaperOnAllMonitorsAsync(items[0]).GetAwaiter().GetResult();
            Wait(1200);
            if (!players[0].AudioEnabled || players[1].AudioEnabled)
                throw new InvalidOperationException("Mirrored video played sound twice.");
            service.SetMonitorMuted("right", false);
            if (!players[1].AudioEnabled) throw new InvalidOperationException("Mirror ignored an explicit unmute.");
            service.SetSpannedWallpaperAsync(items[0]).GetAwaiter().GetResult();
            Wait(1200);
            service.SetMonitorVolume(WallpaperService.SpanDeviceId, 2);
            Wait(200);
            if (players.Count != 3 || players.Take(2).Any(p => p.State != WallpaperState.Unloaded) ||
                service.GetMonitorVolume("left") != 5 || audioVideo != null && Math.Abs(players[2].OutputVolume - .02) > .006)
                throw new InvalidOperationException("Spanned audio did not use one independent player.");
            Console.WriteLine("Verified master audio, independent levels, automatic mute, mirror and span.");
        }
        finally { folder.Delete(true); }
    }
}
