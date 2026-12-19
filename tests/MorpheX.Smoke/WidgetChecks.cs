using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MorpheX.Core.Configuration;
using MorpheX.Services;
using MorpheX.Widgets;

namespace MorpheX.Smoke;

internal static class WidgetChecks
{
    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    public static void Run(App app, string folder)
    {
        // Keep the native windows invisible and capture their content directly.
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => { if (sender is Window window) window.Opacity = 0; }));
        Directory.CreateDirectory(folder);
        var service = app.WidgetService;
        var root = app.SettingsService.Settings.Widgets;
        root.MediaShowTrackDetails = root.SysMonShowGpu = root.SysMonShowDisk = false;
        root.ClockShowBackground = root.DayShowBackground = root.WeatherShowBackground = true;
        root.CalendarShowBackground = root.MediaShowBackground = root.SysMonShowBackground = true;
        root.QuoteShowBackground = root.NotesShowBackground = true;
        root.NotesText = "Weekend plans";
        root.DayFontMode = 18;
        root.Design(WidgetKind.Tasks).Items = "Check the forecast\n[x] Pack a bag";
        root.Design(WidgetKind.Photos).Items = Path.Combine(AppContext.BaseDirectory, "Assets", "DefaultWallpapers", "violet-hour.jpg");
        root.Design(WidgetKind.Launcher).Items = "Example.exe";
        root.Design(WidgetKind.Countdown).Target = DateTimeOffset.Now.AddDays(4);
        root.ClockColorMode = root.DayColorMode = root.NotesColorMode = root.QuoteColorMode = 3;
        root.SysMonColorMode = 1;
        foreach (var kind in Enum.GetValues<WidgetKind>()) root.Enable(kind, true);
        var extra = root.Snapshot(false);
        root.Copies.Add(new WidgetCopy(WidgetKind.Clock, extra));
        root.WidgetTheme = 1;
        ThemeService.ApplyTheme("Light");
        service.ApplySettings();
        Pump();
        var frames = service.Frames.ToArray();
        if (frames.Length != Enum.GetValues<WidgetKind>().Length + 1)
            throw new InvalidOperationException("Some widget windows did not open.");
        foreach (var frame in frames)
        {
            frame.Window.Left = frame.Window.Top = -8000;
            frame.Window.Opacity = 0;
            frame.Window.UpdateLayout();
        }

        foreach (bool light in new[] { true, false, true })
        {
            root.WidgetTheme = light ? 1 : 0;
            ThemeService.ApplyTheme(light ? "Light" : "Dark");
            Pump();
            Console.WriteLine("Checking " + (light ? "light" : "dark"));
            foreach (var frame in frames)
            {
                frame.Window.UpdateLayout();
                var menu = frame.Window.ContextMenu!;
                if (menu.Items.OfType<MenuItem>().Any(i => i.HasItems))
                    throw new InvalidOperationException($"Nested menu for {frame.Kind}");
                if (menu.Foreground is not SolidColorBrush fg || menu.Background is not SolidColorBrush bg ||
                    (light ? bg.Color.R - fg.Color.R : fg.Color.R - bg.Color.R) < 115)
                    throw new InvalidOperationException($"Menu contrast for {frame.Kind}: {menu.Foreground} on {menu.Background}");
            }
            // Show fixture media controls without enabling the Windows media session.
            var media = (MediaWidget)frames.Single(f => f.Kind == WidgetKind.Media).Window;
            foreach (var name in new[] { "HeaderRow", "TrackInfoRow", "ControlsRow" })
                ((FrameworkElement)media.FindName(name)).Visibility = Visibility.Visible;
            media.Height = 190;
            media.UpdateLayout();
            RenderMenu(frames.Single(f => f.Kind == WidgetKind.Day).Window.ContextMenu!, folder, light);
            Render(frames, light, folder);
        }

        // Cycle every layout on existing windows, with the opposite card brightness to the shell.
        for (int style = 0; style < 4; style++)
        {
            foreach (var f in frames)
            {
                f.Design.StyleIndex = style;
                f.Design.PanelColor = style % 2 == 0 ? "#17243A" : "#FFF8EB";
                f.Design.PanelEnd = style % 2 == 0 ? "#362754" : "";
                f.Design.PanelOpacity = .92;
                f.Design.Radius = 19;
                f.Refresh();
                f.Window.UpdateLayout();
                if (f.Window is SystemMonitorWidget monitor)
                {
                    for (int j = 0; j < 16; j++)
                        monitor.ApplyMetrics(new MorpheX.Core.Services.SystemMetrics {
                            CpuPercent = 20 + j * 13 % 57, RamPercent = 49 + j, GpuPercent = 72 - j * 11 % 45, DiskPercent = 2 + j % 7 });
                    if (monitor.CardBorder.CornerRadius.TopLeft != 19 || Math.Abs(monitor.CardBorder.Background.Opacity - .92) > .01)
                        throw new InvalidOperationException("Custom meter card settings were lost.");
                    if (style == 0 && monitor.CpuArc.Data is PathGeometry p &&
                        Math.Abs(p.Figures[0].StartPoint.Y - (3 + monitor.CpuTrack.StrokeThickness / 2)) > .001)
                        throw new InvalidOperationException("Ring and track do not share a centerline.");
                }
            }
            Pump();
            Render(frames, style % 2 != 0, Directory.CreateDirectory(Path.Combine(folder, $"style-{style}")).FullName);
        }
        foreach (var f in frames) { f.Design.StyleIndex = 0; f.Refresh(); }
        service.LockAll(true);
        service.SetEditing(true);
        Pump();
        foreach (var frame in frames)
        {
            var menu = frame.Window.ContextMenu!;
            var toggle = menu.Items.OfType<MenuItem>().Single(i => Equals(i.Header, "Unlock position"));
            toggle.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Pump();
            if (frame.Design.Locked || frames.Any(f => f != frame && !f.Design.Locked))
                throw new InvalidOperationException($"Lock isolation for {frame.Kind}");
            frame.Window.UpdateLayout();
            var center = new Point(frame.Window.ActualWidth / 2, frame.Window.ActualHeight / 2);
            var hit = frame.Window.InputHitTest(center) as DependencyObject;
            while (hit != null && hit is not Thumb) hit = VisualTreeHelper.GetParent(hit);
            if (hit is not Thumb) throw new InvalidOperationException($"No move handle on {frame.Kind}");
            frame.MoveTo(-7900, -7800);
            Pump();
            if (Math.Abs(frame.Window.Left + 7900) > 2 || Math.Abs(frame.Window.Top + 7800) > 2)
                throw new InvalidOperationException($"Move failed for {frame.Kind}");
            toggle.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            frame.MoveTo(-7600, -7500);
            if (!frame.Design.Locked || Math.Abs(frame.Window.Left + 7900) > 2)
                throw new InvalidOperationException($"Position lock failed for {frame.Kind}");
        }
        service.SetEditing(false);
        service.LockAll(true);
        var unlock = frames[0].Window.ContextMenu!.Items.OfType<MenuItem>()
            .Single(i => Equals(i.Header, "Unlock to move and resize"));
        if (!unlock.IsEnabled) throw new InvalidOperationException("Locked widget cannot enter edit mode.");
        unlock.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Pump();
        if (!service.IsEditing(frames[0]) || frames[0].Locked || frames.Skip(1).Any(f => !f.Locked || service.IsEditing(f)))
            throw new InvalidOperationException("Unlock and edit affected another widget.");
        service.SetEditing(false);
        service.LockAll(false);
        var single = frames[0];
        var actions = single.Window.ContextMenu!.Items.OfType<MenuItem>().ToArray();
        var move = actions.Single(i => Equals(i.Header, "Move and resize"));
        move.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Pump();
        if (!service.IsEditing(single) || frames.Skip(1).Any(service.IsEditing))
            throw new InvalidOperationException("A single-widget edit affected other windows.");
        actions.Single(i => Equals(i.Header, "Lock position")).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        if (service.Editing || !single.Locked || frames.Skip(1).Any(f => f.Locked))
            throw new InvalidOperationException("A lock affected the wrong widget.");
        var snapshot = root.Snapshot();
        if (!snapshot.Design(single.Kind).Locked || snapshot.Copies[0].Options.Design(WidgetKind.Clock).Locked)
            throw new InvalidOperationException("The profile did not preserve independent locks.");
        var copy = frames.Single(f => f.Options == extra);
        var original = frames.Single(f => f.Options == root && f.Kind == WidgetKind.Clock);
        // Exercise the editor path in addition to the desktop menus, including a hidden copy.
        service.LockAll(false);
        service.SetLocked(WidgetKind.Clock, extra, true);
        if (!copy.Locked || original.Locked) throw new InvalidOperationException("Locking a copy locked the original.");
        service.SetLocked(WidgetKind.Clock, root, true);
        service.SetLocked(WidgetKind.Clock, extra, false);
        if (copy.Locked || !original.Locked) throw new InvalidOperationException("Unlocking a copy unlocked the original.");
        extra.ClockEnabled = false;
        service.ApplySettings();
        service.LockAll(true);
        service.SetLocked(WidgetKind.Clock, root, false);
        extra.ClockEnabled = true;
        service.ApplySettings();
        Pump();
        if (original.Locked || service.Find(WidgetKind.Clock, extra)?.Locked != true)
            throw new InvalidOperationException("Unlocking the original unlocked a hidden copy.");
        Console.WriteLine($"Checked {frames.Length} windows, themes, menus, movement and independent locks.");
        service.ClearAll();
        Pump();
        if (service.Frames.Count != 0 || Enum.GetValues<WidgetKind>().Any(root.Enabled) ||
            extra.ClockEnabled || root.Copies.Count != 1 || root.NotesText != "Weekend plans")
            throw new InvalidOperationException("Clear all lost content or left a widget running.");
        CheckSwitching(app, root);
    }

    private static void CheckSwitching(App app, WidgetSettings widgets)
    {
        static void Finish(Task<bool> transition)
        {
            while (!transition.IsCompleted) { Pump(); Thread.Sleep(10); }
            if (!transition.GetAwaiter().GetResult()) throw new InvalidOperationException("Profile switch failed.");
            Pump();
        }

        var settings = app.SettingsService.Settings;
        var profiles = app.ProfileService;
        string original = profiles.ActiveProfileId!;
        void Switch(string id) => Finish(profiles.ApplyProfileAsync(id, app.WallpaperService, app.LibraryService, app.WidgetService));
        widgets.ClockEnabled = true;
        widgets.ClockX = 123;
        widgets.ClockY = 78;
        var clock = widgets.Design(WidgetKind.Clock);
        clock.Font = "system:Segoe UI";
        clock.Layout = ClockLayout.Stacked;
        clock.Scale = 1.25;
        clock.Radius = 17;
        var second = widgets.Copies.Single().Options;
        second.ClockEnabled = true;
        second.ClockX = 510;
        second.Design(WidgetKind.Clock).Font = "system:Georgia";
        settings.MonitorAssignments["offline"] = new() { WallpaperId = "sample", Volume = 17 };
        settings.Playback.PlaybackRate = 0.75f;
        settings.Performance.ApplyPreset(Core.Models.PerformancePreset.MaximumEfficiency);
        settings.Performance.AppRules["test.exe"] = Core.Models.AppPlaybackAction.Mute;
        app.WidgetService.ApplySettings();
        Pump();
        settings.Audio.Enabled = true;
        settings.Audio.Volume = 28;
        settings.Audio.MuteOnOtherAudio = false;
        settings.MonitorAssignments["second"] = new() { Volume = 71, AudioMuted = true };
        if (settings.AutosaveProfiles) throw new InvalidOperationException("Autosave must default to off.");
        app.WidgetService.SetLocked(WidgetKind.Clock, widgets, true);
        app.WidgetService.SetLocked(WidgetKind.Clock, second, false);
        clock.PanelColor = "#132C41";
        second.Design(WidgetKind.Clock).PanelColor = "#FFEEDD";
        second.Design(WidgetKind.Clock).PanelEnd = "#FFF8ED";
        Finish(profiles.SaveActiveProfileAsync(original));
        clock.PanelColor = "#224455";
        app.WidgetService.SetLocked(WidgetKind.Clock, widgets, false);
        app.WidgetService.SetLocked(WidgetKind.Clock, second, true);
        settings.Audio.Enabled = false;
        settings.Audio.Volume = 12;
        settings.Audio.MuteOnOtherAudio = true;
        settings.MonitorAssignments["second"].AudioMuted = false;
        settings.MonitorAssignments["offline"].Volume = 81;
        settings.MonitorAssignments["offline"].WallpaperId = "unsaved";
        widgets.Design(WidgetKind.Clock).Font = "system:Arial";
        Finish(profiles.CreateProfileAsync("Blank", app));
        string empty = profiles.ActiveProfileId!;
        if (widgets.Copies.Count != 0 || Enum.GetValues<WidgetKind>().Any(widgets.Enabled) ||
            settings.MonitorAssignments.Count != 0 || app.WidgetService.Frames.Count != 0 ||
            widgets.NotesText == "Weekend plans" || settings.Playback.PlaybackRate != 1 ||
            settings.Performance.AppRules.Count != 0 || settings.Performance.Preset != Core.Models.PerformancePreset.Balanced)
            throw new InvalidOperationException("New profile inherited the outgoing scene.");
        settings.AutosaveProfiles = true;
        widgets.NotesText = "Empty desktop";
        Switch(original);
        settings.AutosaveProfiles = false;
        if (!settings.Audio.Enabled || settings.Audio.Volume != 28 || settings.Audio.MuteOnOtherAudio ||
            settings.MonitorAssignments["second"].AudioMuted != true || settings.MonitorAssignments["second"].Volume != 71)
            throw new InvalidOperationException("Unsaved audio leaked between profiles.");
        if (settings.MonitorAssignments["offline"].WallpaperId != "sample") throw new InvalidOperationException("Unsaved wallpaper leaked.");
        var restored = widgets.Design(WidgetKind.Clock);
        if (restored.PanelColor != "#132C41" || widgets.Copies.Single().Options.Design(WidgetKind.Clock).PanelEnd != "#FFF8ED")
            throw new InvalidOperationException("Profile lost its independent card colors.");
        if (!restored.Locked || widgets.Copies.Single().Options.Design(WidgetKind.Clock).Locked ||
            app.WidgetService.Frames.Count(f => f.Locked) != 1)
            throw new InvalidOperationException("Clock locks did not restore independently.");
        if (app.WidgetService.Frames.Count != 2 || widgets.ClockX != 123 || widgets.ClockY != 78 ||
            restored.Layout != ClockLayout.Stacked || restored.Scale != 1.25 || restored.Radius != 17 ||
            restored.Font != "system:Segoe UI" || widgets.Copies.Single().Options.Design(WidgetKind.Clock).Font != "system:Georgia" ||
            widgets.NotesText != "Weekend plans" || settings.MonitorAssignments["offline"].Volume != 17 ||
            settings.Playback.PlaybackRate != 0.75f || settings.Performance.Preset != Core.Models.PerformancePreset.MaximumEfficiency ||
            settings.Performance.AppRules["test.exe"] != Core.Models.AppPlaybackAction.Mute)
            throw new InvalidOperationException("The populated profile did not restore both clocks and display settings.");
        Finish(profiles.CreateProfileAsync("Copy", app, copyCurrent: true));
        widgets.Copies.Single().Options.Design(WidgetKind.Clock).Font = "system:Arial";
        settings.MonitorAssignments["offline"].Volume = 40;
        app.WidgetService.ClearAll();
        Switch(empty);
        if (widgets.Copies.Count > 0 || widgets.NotesText != "Empty desktop" || settings.MonitorAssignments.Count != 0)
            throw new InvalidOperationException("Empty profile changed after switching.");
        Switch(original);
        if (app.WidgetService.Frames.Count != 2 || widgets.Copies.Single().Options.Design(WidgetKind.Clock).Font != "system:Georgia" ||
            settings.MonitorAssignments["offline"].Volume != 17)
            throw new InvalidOperationException("Copy shared data with the source profile.");
        Console.WriteLine("Checked clearing, blank profiles, copied profiles and live layout restoration.");
    }

    private static void RenderMenu(ContextMenu menu, string folder, bool light)
    {
        menu.Measure(new Size(500, 600));
        menu.Arrange(new Rect(menu.DesiredSize));
        menu.UpdateLayout();
        var target = new RenderTargetBitmap((int)Math.Ceiling(menu.ActualWidth * 1.5),
            (int)Math.Ceiling(menu.ActualHeight * 1.5), 144, 144, PixelFormats.Pbgra32);
        target.Render(menu);
        var image = new PngBitmapEncoder();
        image.Frames.Add(BitmapFrame.Create(target));
        using var output = File.Create(Path.Combine(folder, light ? "menu-light.png" : "menu-dark.png"));
        image.Save(output);
    }

    private static void Render(WidgetFrame[] frames, bool light, string folder)
    {
        var sheet = new DrawingVisual();
        using (var dc = sheet.RenderOpen())
        {
            dc.DrawRectangle(light ? Brushes.LightGray : Brushes.DimGray, null, new Rect(0, 0, 1600, 1120));
            for (int i = 0; i < frames.Length; i++)
            {
                var element = (FrameworkElement)frames[i].Window.Content;
                var scale = Math.Min(1, Math.Min(380 / element.ActualWidth, 260 / element.ActualHeight));
                double width = element.ActualWidth * scale, height = element.ActualHeight * scale;
                dc.DrawRectangle(new VisualBrush(element), null,
                    new Rect(400 * (i % 4) + (400 - width) / 2, 280 * (i / 4) + (280 - height) / 2, width, height));
            }
        }
        var bitmap = new RenderTargetBitmap(1600, 1120, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(sheet);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, light ? "light.png" : "dark.png"));
        png.Save(file);
    }
}
