using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MorpheX.Core.Configuration;
using MorpheX.Core.Providers;
using MorpheX.Core.Models;
using MorpheX.Core.Services;
using MorpheX.Services;
using MorpheX.Widgets;

namespace MorpheX.Smoke;

// This isolated shell never starts the tray, opens a wallpaper host or reads a desktop profile.
internal sealed class StoreScreenshots(string folder) : App(folder)
{
    protected override void OnStartup(StartupEventArgs e) { }

    private static void Pump() =>
        System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    public static void Capture()
    {
        if (!File.Exists("MorpheX.slnx")) throw new InvalidOperationException("Run from the project root.");
        var folder = Directory.CreateTempSubdirectory("MorpheX-Captures-");
        try
        {
            var app = new StoreScreenshots(folder.FullName);
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            // Load the source dictionary on the test Application without starting App.xaml.
            var document = System.Xml.Linq.XDocument.Load("src/MorpheX/App.xaml");
            var root = document.Root!;
            var resources = root.Elements().Single().Elements().Single();
            foreach (var ns in root.Attributes().Where(a => a.IsNamespaceDeclaration))
                resources.SetAttributeValue(ns.Name, ns.Value);
            System.Reflection.Assembly.Load("Wpf.Ui");
            app.Resources = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(resources.ToString());
            Pump();
            app.ProfileService = new ProfileService(app.SettingsService);
            app.WidgetService = new WidgetService(app.SettingsService.Settings.Widgets);
            app.WallpaperService = new WallpaperService(app.MonitorService, app.SettingsService,
                new WallpaperProviderFactory(), app.LibraryService);
            Task.Run(() => app.LibraryService.LoadAsync()).GetAwaiter().GetResult();
            app.LibraryService.Wallpapers[0].IsFavorite = true;
            var profile = app.ProfileService.Profiles.First();
            profile.Name = "Evening";
            profile.IncludeWallpaper = false;
            ThemeService.ApplyTheme("Dark");
            var window = new MainWindow
            {
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -8000,
                Top = -8000
            };
            window.Show();
            Pump();
            window.Left = window.Top = -8000;
            // Four columns fit the complete starter library at this window size.
            window.Width = 1440;
            window.Height = 810;
            ThemeService.ApplyTheme("Dark");
            Save(window, "library");
            window.Width = 1280;
            window.Height = 720;
            window.NavigateTo(typeof(WidgetsPage));
            Save(window, "widgets");
            var page = (WidgetsPage)window.CurrentPage!;
            page.OpenEditor(WidgetKind.Clock);
            var choices = (UniformGrid)page.FindName("StyleChoices");
            ((Button)choices.Children[(int)ClockLayout.Stacked]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Save(window, "clock");
            app.SettingsService.Settings.Widgets.DayFontMode = 18;
            page.OpenEditor(WidgetKind.Day);
            ((ComboBox)page.FindName("FontCategory")).SelectedItem = "Futuristic";
            Save(window, "typefaces");
            // Exercise every editor at the smallest supported window size as well.
            window.Width = 720;
            window.Height = 560;
            foreach (var kind in Enum.GetValues<WidgetKind>())
            {
                page.OpenEditor(kind);
                window.UpdateLayout();
                if (page.FindName("Scroll") is not ScrollViewer scroll ||
                    scroll.ExtentWidth > scroll.ViewportWidth + 1)
                    throw new InvalidOperationException($"Unexpected editor overflow for {kind}.");
            }
            window.Width = 1280;
            window.Height = 720;
            profile.Widgets.ClockEnabled = true;
            profile.Widgets.Design(WidgetKind.Clock).Layout = ClockLayout.Stacked;
            profile.Widgets.DayEnabled = true;
            var work = new DesktopProfile { Name = "Deep work", IncludeWallpaper = false };
            work.Widgets.Enable(WidgetKind.Tasks, true);
            work.Widgets.Enable(WidgetKind.Focus, true);
            work.Widgets.CalendarEnabled = true;
            app.SettingsService.Settings.Profiles.Add(work);
            window.NavigateTo(typeof(ProfilesPage));
            Save(window, "profiles");
            window.NavigateTo(typeof(EffectsPage));
            Save(window, "effects");
            ThemeService.ApplyTheme("Light");
            window.NavigateTo(typeof(SettingsPage));
            Save(window, "settings");
            window.ReleaseUiResources();
            app.WidgetService.Dispose();
            Pump();
        }
        finally { folder.Delete(recursive: true); }
    }

    private static void Save(Window window, string name)
    {
        // Allow navigation, image decode and the entrance transition to finish.
        for (int i = 0; i < 30; i++) { Pump(); Thread.Sleep(12); }
        window.UpdateLayout();
        if (window.ActualWidth != window.Width || window.ActualHeight != window.Height ||
            window.ActualWidth * 9 != window.ActualHeight * 16)
            throw new InvalidOperationException("Unexpected window size.");
        double dpi = 96 * 1920 / window.ActualWidth;
        var image = new RenderTargetBitmap(1920, 1080, dpi, dpi, PixelFormats.Pbgra32);
        image.Render(window);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        Directory.CreateDirectory("docs/images");
        using var file = File.Create(Path.Combine("docs", "images", name + ".png"));
        png.Save(file);
        Console.WriteLine($"Saved {name}.png");
    }
}
