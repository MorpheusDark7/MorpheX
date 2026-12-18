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
        Console.WriteLine($"Checked {frames.Length} windows, themes, menus, movement and independent locks.");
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
