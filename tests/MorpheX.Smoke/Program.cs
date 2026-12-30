using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using MorpheX.Core.Configuration;
using MorpheX.Core.Desktop;
using MorpheX.Core.Providers;
using MorpheX.Core.Models;
using MorpheX.Core.Services;
using MorpheX.Services;
using MorpheX.Widgets;
using Wpf.Ui.Appearance;
using Wpf.Ui.Markup;

namespace MorpheX.Smoke;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args is ["--font-check", var path])
        {
            StoreScreenshots.CheckDisplayFont(path);
            return;
        }
        if (args is ["--memory-check"] or ["--memory-check", "--video" or "--one-video" or "--software"])
        {
            MemoryChecks.Run(args.Length == 1 ? 0 : args[1] == "--one-video" ? 1 : 2, !args.Contains("--software"));
            return;
        }
        if (args is ["--performance-check"])
        {
            PerformanceChecks.Run();
            return;
        }
        if (args is ["--startup-check"])
        {
            StoreScreenshots.CheckStartup();
            return;
        }
        if (args is ["--playback-check", var video])
        {
            PlaybackChecks.Run(video);
            return;
        }
        if (args is ["--playback-check"])
        {
            PlaybackChecks.Run();
            return;
        }
        if (args is ["--widget-check"])
        {
            StoreScreenshots.Capture(Path.GetFullPath("dist/widget-review"));
            return;
        }
        if (args is ["--screenshots"])
        {
            StoreScreenshots.Capture();
            return;
        }
        ResetChecks.RunAsync().GetAwaiter().GetResult();
        CheckLibraryAsync().GetAwaiter().GetResult();
        CheckProfilesAsync().GetAwaiter().GetResult();
        CheckLockedSettingsAsync().GetAwaiter().GetResult();
        CheckRandomShortcutAsync().GetAwaiter().GetResult();
        CheckVisualizerRate();
        if (PlaylistService.StepIndex(0, 3, true) != 2 || PlaylistService.StepIndex(1, 3, true) != 0 ||
            PlaylistService.StepIndex(2, 3, false) != 0 || PlaylistService.StepIndex(-1, 3, false) != 0)
            throw new InvalidOperationException("Wallpaper step direction or wraparound failed.");
        CheckAudioRule();
        CheckDisplayLayouts();
        CheckWallpaperHost();
        CheckTrayClocks();
        Console.WriteLine("MorpheX smoke checks passed.");
    }

    private static void CheckVisualizerRate()
    {
        foreach (double refresh in new[] { 30, 59.94, 60, 75, 100, 120, 144, 165, 240 })
        {
            // Offset the start and vary each frame by up to 1 ms, as display timestamps do.
            var next = TimeSpan.Zero;
            int updates = 0, frames = (int)(refresh * 20);
            for (int i = 0; i < frames; i++)
                if (Widgets.MediaWidget.FrameDue(TimeSpan.FromMilliseconds(5000 + i * 1000 / refresh + i * 7 % 5 / 4d), ref next)) updates++;
            if (updates is < 580 or > 620)
                throw new InvalidOperationException($"Visualizer runs at {updates / 20d} updates a second on a {refresh} Hz display.");
        }
    }

    private static async Task CheckLockedSettingsAsync()
    {
        var folder = Directory.CreateTempSubdirectory("MorpheX-Locked-");
        try
        {
            var file = Path.Combine(folder.FullName, "settings.json");
            var saved = new SettingsService(folder.FullName);
            saved.Settings.Widgets.NotesText = "keep me";
            await saved.SaveAsync();
            var original = await File.ReadAllTextAsync(file);

            var brief = new SettingsService(folder.FullName);
            Task load;
            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                load = brief.LoadAsync();
                await Task.Delay(300);
            }
            await load;
            if (brief.Settings.Widgets.NotesText != "keep me" || await File.ReadAllTextAsync(file) != original)
                throw new InvalidOperationException("A brief lock reset the saved settings.");

            // A leftover .tmp file would mean the app still tried to save defaults.
            bool stopped = false;
            using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Delete))
            {
                try { await new SettingsService(folder.FullName).LoadAsync(); }
                catch (IOException) { stopped = true; }
            }
            if (!stopped || await File.ReadAllTextAsync(file) != original || File.Exists(file + ".tmp"))
                throw new InvalidOperationException("Unreadable settings were replaced with defaults.");
        }
        finally { folder.Delete(recursive: true); }
    }

    // Only the calls used by wallpaper rotation need an answer.
    public class RotationTarget : System.Reflection.DispatchProxy
    {
        public WallpaperInfo? Active;

        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case nameof(IWallpaperService.SetWallpaperOnAllMonitorsAsync):
                    Active = (WallpaperInfo)args![0]!;
                    return Task.CompletedTask;
                case nameof(IWallpaperService.GetAllActiveWallpapers):
                    return Active == null ? Array.Empty<WallpaperInfo>() : new[] { Active };
                case "get_" + nameof(IMonitorService.Monitors):
                    return Array.Empty<MonitorInfo>();
                default:
                    return null;
            }
        }
    }

    private static async Task CheckRandomShortcutAsync()
    {
        var folder = Directory.CreateTempSubdirectory("MorpheX-Random-");
        try
        {
            var settings = new SettingsService(folder.FullName);
            var library = new LibraryService(folder.FullName);
            await library.LoadAsync();
            var wallpapers = System.Reflection.DispatchProxy.Create<IWallpaperService, RotationTarget>();
            var target = (RotationTarget)(object)wallpapers;
            var playback = System.Reflection.DispatchProxy.Create<IPlaybackService, RotationTarget>();
            var monitors = System.Reflection.DispatchProxy.Create<IMonitorService, RotationTarget>();
            using var playlist = new PlaylistService(wallpapers, library, monitors, settings, playback);
            using var hotkeys = new HotkeyService(settings, playback, wallpapers, playlist);

            // A single favorite must not limit a shortcut that promises the whole library.
            settings.Settings.Playlist.Source = PlaylistSource.FavoritesOnly;
            var favorite = target.Active = library.Wallpapers[0];
            favorite.IsFavorite = true;
            for (int i = 0; i < 20; i++)
            {
                var before = target.Active;
                hotkeys.HandleHotkey(HotkeyService.HOTKEY_ID_RANDOM_WALLPAPER);
                if (target.Active == before)
                    throw new InvalidOperationException("Random Wallpaper shortcut did not change the wallpaper.");
            }
            playlist.ResetForProfileChange();
            target.Active = favorite;
            await playlist.TriggerRandomWallpaperAsync();
            await playlist.TriggerPreviousWallpaperAsync();
            if (target.Active != favorite)
                throw new InvalidOperationException("Previous did not undo a random wallpaper.");
        }
        finally { folder.Delete(recursive: true); }
    }

    private static void CheckAudioRule()
    {
        uint other = (uint)Environment.ProcessId + 1;
        if (AudioPeakMeter.IsExternalSession(0, (uint)Environment.ProcessId, 1) ||
            AudioPeakMeter.IsExternalSession(0x0889000D, other, 1) ||
            AudioPeakMeter.IsExternalSession(0, 0, 1) || AudioPeakMeter.IsExternalSession(0, other, 0) ||
            !AudioPeakMeter.IsExternalSession(0, other, 1))
            throw new InvalidOperationException("Audio session ownership or activity was ignored.");
        var rule = new AudioMuteRule();
        if (rule.Sample(other, 1000) || rule.Sample(other, 1010) || rule.Sample(0, 2000) ||
            rule.Sample(other, 3000) || rule.Sample(other + 1, 4000) || !rule.Sample(other + 1, 5000) ||
            !rule.Sample(0, 8000) || !rule.Sample(other + 1, 8500) || !rule.Sample(0, 12000) || rule.Sample(0, 12500))
            throw new InvalidOperationException("Audio auto-mute cycled during speech or ignored the quiet period.");
        rule.Sample(other, 13000);
        rule.Sample(other, 14000);
        rule.Reset();
        if (rule.Sample(other, 14100)) throw new InvalidOperationException("Old profile left a temporary mute.");
    }

    private static void CheckDisplayLayouts()
    {
        var main = new MonitorInfo { DeviceId = "main", IsPrimary = true, Bounds = new(0, 0, 2560, 1440), DpiScale = 1.5 };
        var left = new MonitorInfo { DeviceId = "left", Bounds = new(-1080, -480, 1080, 1920) };
        var top = new MonitorInfo { DeviceId = "top", Bounds = new(0, -1080, 1920, 1080), DpiScale = 1.25 };
        MonitorInfo[] screens = [left, main, top];
        if (DisplayLayout.SpanBounds(screens) != new System.Drawing.Rectangle(-1080, -1080, 3640, 2520) ||
            !DisplayLayout.SpanBounds([]).IsEmpty)
            throw new InvalidOperationException("Span did not cover the physical desktop.");
        var s = new AppSettings();
        s.MonitorAssignments["main"] = new() { WallpaperId = "a" };
        s.MonitorAssignments["left"] = new() { WallpaperId = "b" };
        s.MonitorAssignments["SPAN"] = new() { WallpaperId = "c" };
        if (!DisplayLayout.RestoreTargets(screens, s).SequenceEqual([("left", "b"), ("main", "a")]))
            throw new InvalidOperationException("Per-display assignments changed.");
        s.Display.PlacementMode = "Duplicate";
        if (!DisplayLayout.RestoreTargets(screens, s).SequenceEqual([("left", "a"), ("main", "a"), ("top", "a")]))
            throw new InvalidOperationException("Mirror did not include the new display.");
        s.Display.MirroredWallpaperId = "b";
        if (DisplayLayout.RestoreTargets([top], s).Single() != ("top", "b"))
            throw new InvalidOperationException("Mirror failed after disconnect.");
        s.Display.PlacementMode = "Span";
        if (DisplayLayout.RestoreTargets(screens, s).Single() != ("SPAN", "c"))
            throw new InvalidOperationException("Span restored independent wallpapers.");
        s.MonitorAssignments["SPAN"].WallpaperId = null;
        if (DisplayLayout.RestoreTargets(screens, s).Any())
            throw new InvalidOperationException("Cleared span returned after restart.");
    }

    private static void CheckWallpaperHost()
    {
        // Use an isolated parent HWND instead of changing the user's desktop.
        using var parent = new HwndSource(new HwndSourceParameters("Wallpaper test")
        {
            PositionX = -8000, PositionY = -6000, Width = 960, Height = 540, WindowStyle = unchecked((int)0x80000000)
        });
        using var host = new WallpaperHostWindow();
        if (!host.Create(parent.Handle, -7900, -5900, 320, 180) ||
            !NativeMethods.GetWindowRect(host.Handle, out var first) ||
            first.ToRectangle() != new System.Drawing.Rectangle(-7900, -5900, 320, 180))
            throw new InvalidOperationException("Wallpaper host was offset on creation.");
        host.Reposition(-7990, -5990, 640, 480);
        if (!NativeMethods.GetWindowRect(host.Handle, out var moved) ||
            moved.ToRectangle() != new System.Drawing.Rectangle(-7990, -5990, 640, 480))
            throw new InvalidOperationException("Wallpaper host was offset after resize.");

        using var source = new System.Drawing.Bitmap(200, 100);
        using (var g = System.Drawing.Graphics.FromImage(source))
        {
            g.Clear(System.Drawing.Color.Red);
            g.FillRectangle(System.Drawing.Brushes.Blue, 50, 0, 100, 100);
        }
        using var fill = ImageWallpaperProvider.ScaleImage(source, 100, 100, ScalingMode.Fill);
        using var fit = ImageWallpaperProvider.ScaleImage(source, 100, 100, ScalingMode.Fit);
        using var stretch = ImageWallpaperProvider.ScaleImage(source, 100, 100, ScalingMode.Stretch);
        var (crop, _) = WindowsVideoPlayer.Layout(ScalingMode.Fill, 100, 100, 2);
        var (_, bars) = WindowsVideoPlayer.Layout(ScalingMode.Fit, 100, 100, 2);
        var (full, target) = WindowsVideoPlayer.Layout(ScalingMode.Stretch, 100, 100, 2);
        var (portrait, _) = WindowsVideoPlayer.Layout(ScalingMode.Fill, 100, 100, .5);
        if (crop.Left != .25f || crop.Right != .75f || bars.Top != 25 || bars.Bottom != 75 ||
            full.Left != 0 || full.Right != 1 || target.Top != 0 || target.Bottom != 100 ||
            portrait.Top != .25f || portrait.Bottom != .75f)
            throw new InvalidOperationException("Windows video scaling changed aspect or centering.");
        if (fill.GetPixel(10, 10).B < 240 || fit.GetPixel(10, 10).ToArgb() != System.Drawing.Color.Black.ToArgb() ||
            fit.GetPixel(50, 50).B < 240 || stretch.GetPixel(10, 10).R < 240)
            throw new InvalidOperationException("Crop, fit or stretch rendered the wrong pixels.");
    }

    private static async Task CheckLibraryAsync()
    {
        var folder = Directory.CreateTempSubdirectory("MorpheX-Smoke-");
        try
        {
            var library = new LibraryService(folder.FullName);
            await library.LoadAsync();
            var items = library.Wallpapers;
            var videos = items.Where(w => w.Type == WallpaperType.Video).ToList();
            if (videos.Count != 2 || items.Count != 8 ||
                items.Any(w => !File.Exists(w.ThumbnailPath) || !File.Exists(w.SourcePath)) ||
                videos.Any(w => w.Duration != 10 || !w.ThumbnailPath!.Contains("Posters")))
                throw new InvalidOperationException("Check bundled media, durations and preview files.");

            var ids = items.Select(w => w.Id).ToArray();
            await library.LoadAsync();
            if (!ids.SequenceEqual(library.Wallpapers.Select(w => w.Id)))
                throw new InvalidOperationException("Sample IDs changed on reload.");

            videos[0].Tags.Clear();
            await library.RemoveWallpaperAsync(videos[0].Id);
            var reopened = new LibraryService(folder.FullName);
            await reopened.LoadAsync();
            if (reopened.Wallpapers.Count != ids.Length - 1 ||
                reopened.Wallpapers.Any(w => w.SourcePath == videos[0].SourcePath))
                throw new InvalidOperationException("Sample removal did not persist.");

            // Recreate a pre-dismissal library with only one of the original four stills retained.
            var path = Path.Combine(folder.FullName, "library.json");
            var legacy = System.Text.Json.Nodes.JsonNode.Parse(await File.ReadAllTextAsync(path))!;
            legacy.AsObject().Remove("dismissedDefaultWallpapers");
            var rows = legacy["wallpapers"]!.AsArray();
            var kept = rows.Single(w => Path.GetFileName((string?)w!["sourcePath"]) == "fluid-ribbon.jpg")!;
            string keptId = (string)kept["id"]!;
            rows.Clear();
            rows.Add(kept);
            await File.WriteAllTextAsync(path, legacy.ToJsonString());
            await reopened.LoadAsync();
            if (reopened.Wallpapers.Count != 5 || !reopened.Wallpapers.Any(w => w.Id == keptId))
                throw new InvalidOperationException("Updating an old library resurrected removed stills or replaced a retained item.");
            await reopened.ClearAllWallpapersAsync();
            await reopened.LoadAsync();
            if (reopened.Wallpapers.Count != 0)
                throw new InvalidOperationException("Updating a cleared library brought samples back.");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static async Task CheckProfilesAsync()
    {
        var folder = Directory.CreateTempSubdirectory("MorpheX-Profiles-");
        try
        {
            const string previous = """
                {"settingsVersion":1,"playback":{"useWindowsPlayer":false,"playbackRate":0.75},
                 "performance":{"pauseRule":"onFullscreen","pauseOnBattery":false,"unloadPausedAfter":"oneMinute"}}
                """;
            var old = new SettingsService(folder.FullName);
            string oldPath = Path.Combine(folder.FullName, "settings.json");
            await File.WriteAllTextAsync(oldPath, previous);
            await old.LoadAsync();
            await old.SaveAsync();
            if (old.Settings.Performance.PauseRule != PauseRule.OnFullscreen || old.Settings.Performance.PauseOnBattery ||
                old.Settings.Playback.PlaybackRate != .75f || await File.ReadAllTextAsync(oldPath + ".v1.bak") != previous ||
                (await File.ReadAllTextAsync(oldPath)).Contains("unloadPausedAfter"))
                throw new InvalidOperationException("Playback migration lost old rules or left the unload timer enabled.");
            File.Delete(oldPath + ".pre-layout.bak");

            const string original = "{\"widgets\":{\"clockFontMode\":2,\"clockX\":144,\"notesText\":\"original\"}}";
            string file = Path.Combine(folder.FullName, "settings.json");
            await File.WriteAllTextAsync(file, original);
            var service = new SettingsService(folder.FullName);
            await service.LoadAsync();
            var live = service.Settings.Widgets;
            if (live.ClockX != 144 || live.ClockFontMode != 2 || live.NotesText != "original" ||
                await File.ReadAllTextAsync(file + ".pre-layout.bak") != original)
                throw new InvalidOperationException("Legacy settings or backup changed.");

            if (await File.ReadAllTextAsync(file + ".v0.bak") != original)
                throw new InvalidOperationException("Missing settings upgrade backup.");
            var extra = new WidgetSettings { ClockEnabled = true, ClockFontSize = 3 };
            extra.Design(WidgetKind.Clock).Scale = .8;
            extra.Design(WidgetKind.Clock).Locked = true;
            extra.Design(WidgetKind.Clock).TimeZone = "UTC";
            live.Copies.Add(new(WidgetKind.Clock, extra));
            live.Design(WidgetKind.Clock).Layout = ClockLayout.Stacked;
            live.Design(WidgetKind.Tasks).Items = "Write tests";
            live.FavoriteFonts.Add("preset:18");
            var saved = DesktopProfile.CloneWidgetSettings(live);
            extra.Design(WidgetKind.Clock).TimeZone = "";
            live.Design(WidgetKind.Clock).Layout = ClockLayout.Ring;
            live.FavoriteFonts.Clear();
            live.CopyFrom(saved);
            live.Design(WidgetKind.Tasks).Items = "Changed";
            if (saved.Design(WidgetKind.Tasks).Items != "Write tests")
                throw new InvalidOperationException("A profile shares its widget styles with another instance.");
            await service.SaveAsync();
            await service.LoadAsync();
            var restored = service.Settings.Widgets;
            var copy = restored.Copies.Single().Options;
            if (!copy.Design(WidgetKind.Clock).Locked || copy.BaseSizePercent(WidgetKind.Clock) * copy.Design(WidgetKind.Clock).Scale != 140 ||
                await File.ReadAllTextAsync(file + ".v0.bak") != original)
                throw new InvalidOperationException("Widget size, lock or original backup changed.");
            if (restored.Copies.Single().Options.Design(WidgetKind.Clock).TimeZone != "UTC" ||
                restored.Design(WidgetKind.Clock).Layout != ClockLayout.Stacked ||
                restored.FavoriteFonts.Single() != "preset:18" || restored.NotesText != "original")
                throw new InvalidOperationException("Profile options did not survive reload.");

            var profiles = new ProfileService(service);
            string id = profiles.ActiveProfileId!;
            service.Settings.MonitorAssignments["saved"] = new() { WallpaperId = "morning", Volume = 17 };
            await profiles.SaveActiveProfileAsync(id);
            var savedProfile = profiles.Profiles.Single();
            bool Changed()
            {
                var current = new DesktopProfile();
                current.Capture(service.Settings);
                return ProfilesPage.HasChanges(savedProfile, current);
            }
            restored.Design(WidgetKind.Battery);
            service.Settings.General.StartMinimized = true;
            if (Changed()) throw new InvalidOperationException("Opening an editor or changing startup marked a profile dirty.");
            restored.Copies.Single().Options.Design(WidgetKind.Clock).Scale += 1;
            if (!Changed()) throw new InvalidOperationException("Independent copy edit not marked dirty.");
            restored.Copies.Single().Options.Design(WidgetKind.Clock).Scale -= 1;
            service.Settings.MonitorAssignments["saved"].WallpaperId = "temporary";
            if (!Changed()) throw new InvalidOperationException("Wallpaper change not marked dirty.");
            service.Settings.MonitorAssignments["saved"].WallpaperId = "morning";
            if (Changed()) throw new InvalidOperationException("Reverting edits left a dirty indicator.");
            restored.NotesText = "discard";
            service.Settings.MonitorAssignments["saved"].WallpaperId = "temporary";
            await service.SaveAsync();
            if (restored.NotesText != "discard") throw new InvalidOperationException("Live edit reverted too early.");
            var reopened = new SettingsService(folder.FullName);
            await reopened.LoadAsync();
            if (reopened.Settings.Widgets.NotesText != "original" || !reopened.Settings.General.StartMinimized ||
                reopened.Settings.MonitorAssignments["saved"].WallpaperId != "morning" ||
                (await File.ReadAllTextAsync(file)).Contains("discard"))
                throw new InvalidOperationException("Manual profile edits leaked into the startup state.");
            await profiles.SetAutosaveAsync(true);
            service.Settings.Widgets.NotesText = "automatic";
            await service.SaveAsync();
            await reopened.LoadAsync();
            if (!reopened.Settings.AutosaveProfiles || reopened.Settings.Profiles.Single().Widgets.NotesText != "automatic" ||
                reopened.Settings.MonitorAssignments["saved"].WallpaperId != "temporary")
                throw new InvalidOperationException("Autosave did not persist the complete desktop.");
        }
        finally { folder.Delete(recursive: true); }
    }

    private static void CheckBundledFonts()
    {
        // A missing pack URI silently falls back to a Windows font in WPF.
        static IEnumerable<GlyphRunDrawing> Runs(Drawing drawing)
        {
            if (drawing is GlyphRunDrawing run) yield return run;
            if (drawing is DrawingGroup group)
                foreach (var child in group.Children)
                    foreach (var item in Runs(child)) yield return item;
        }

        var fallback = new FontFamily("Segoe UI");
        foreach (string icon in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets", "Wingdings", "Webdings" })
        {
            if (!ReferenceEquals(WidgetFonts.Face("system:" + icon, fallback), fallback))
                throw new InvalidOperationException($"Saved icon font did not fall back: {icon}.");
        }
        if (WidgetFonts.Face("system:Segoe UI", new FontFamily("Arial")).Source != "Segoe UI")
            throw new InvalidOperationException("A normal Windows text font was rejected.");

        foreach (var font in WidgetFonts.Clock.Where(f => f.Id >= 4))
        {
            var face = new Typeface(font.Family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            var sample = new FormattedText("0824WEDNESDAY", System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, face, 36, Brushes.White, 1d);
            var drawing = new DrawingGroup();
            using (var context = drawing.Open()) context.DrawText(sample, new Point());
            var runs = Runs(drawing).ToArray();
            if (runs.Length == 0 || runs.Any(r => r.GlyphRun.GlyphTypeface.FontUri.Scheme != "pack"))
                throw new InvalidOperationException($"Font fallback detected for {font.Name}.");
        }
    }

    private static void CheckTrayClocks()
    {
        // A plain Application keeps the clocks away from real settings and startup services.
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ThemesDictionary { Theme = ApplicationTheme.Dark });
        app.Resources.MergedDictionaries.Add(new ControlsDictionary());
        CheckBundledFonts();
        var clocks = new List<ClockWidget>();
        var options = new List<WidgetSettings>();
        try
        {
            foreach (int preset in new[] { 2, 10 })
            {
                var settings = new WidgetSettings { ClockFontMode = preset, ClockX = -9000 };
                if (preset == 10) settings.Design(WidgetKind.Clock).Layout = ClockLayout.Stacked;
                var clock = new ClockWidget(settings);
                options.Add(settings);
                clocks.Add(clock);
                WidgetWindowHelper.SetupWidgetWindow(clock);
                clock.Show();
            }

            if (app.MainWindow != clocks[0])
                throw new InvalidOperationException("Tray startup did not select the first clock.");

            string[] themes = ["Light", "Dark", "System", "Dark"];
            int pass = 0;
            foreach (var layout in Enum.GetValues<ClockLayout>())
            {
                var mode = themes[pass++ % themes.Length];
                // Leave the first clock on its legacy path throughout.
                if (layout != ClockLayout.Classic)
                {
                    options[1].Design(WidgetKind.Clock).Layout = layout;
                    options[1].ClockShowSeconds = pass % 2 == 0;
                    clocks[1].RefreshFormat();
                }
                ThemeService.ApplyTheme(mode);
                app.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                foreach (var clock in clocks)
                {
                    var source = PresentationSource.FromVisual(clock) as HwndSource;
                    if (clock.ActualWidth <= 0 || clock.ActualHeight <= 0 ||
                        source?.CompositionTarget?.BackgroundColor.A != 0 || app.MainWindow == clock)
                        throw new InvalidOperationException($"Clock surface failed in {mode} mode with {layout}.");
                }
            }
        }
        finally
        {
            foreach (var clock in clocks) clock.Close();
        }
    }
}
