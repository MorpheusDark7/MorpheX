using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using MorpheX.Core.Configuration;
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
    private static void Main()
    {
        CheckLibraryAsync().GetAwaiter().GetResult();
        CheckTrayClocks();
        Console.WriteLine("MorpheX smoke checks passed.");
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

            await library.RemoveWallpaperAsync(videos[0].Id);
            var reopened = new LibraryService(folder.FullName);
            await reopened.LoadAsync();
            if (reopened.Wallpapers.Count != ids.Length - 1 ||
                reopened.Wallpapers.Any(w => w.SourcePath == videos[0].SourcePath))
                throw new InvalidOperationException("Sample removal did not persist.");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static void CheckTrayClocks()
    {
        // A plain Application keeps the clocks away from real settings and startup services.
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ThemesDictionary { Theme = ApplicationTheme.Dark });
        app.Resources.MergedDictionaries.Add(new ControlsDictionary());
        var clocks = new List<ClockWidget>();
        try
        {
            foreach (int preset in new[] { 2, 10 })
            {
                var clock = new ClockWidget(new WidgetSettings { ClockFontMode = preset, ClockX = -9000 });
                clocks.Add(clock);
                WidgetWindowHelper.SetupWidgetWindow(clock);
                clock.Show();
            }

            if (app.MainWindow != clocks[0])
                throw new InvalidOperationException("Tray startup did not select the first clock.");

            foreach (string mode in new[] { "Light", "Dark", "System", "Dark" })
            {
                ThemeService.ApplyTheme(mode);
                app.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                foreach (var clock in clocks)
                {
                    var source = PresentationSource.FromVisual(clock) as HwndSource;
                    if (source?.CompositionTarget?.BackgroundColor.A != 0 || app.MainWindow == clock)
                        throw new InvalidOperationException($"Clock transparency failed in {mode} mode.");
                }
            }
        }
        finally
        {
            foreach (var clock in clocks) clock.Close();
        }
    }
}
