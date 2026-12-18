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

    public static void Capture(string? reviewFolder = null)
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
            if (reviewFolder != null)
            {
                using var defer = app.SettingsService.DeferSavesForProfileTransition();
                WidgetChecks.Run(app, reviewFolder);
                app.WidgetService.Dispose();
                Pump();
                return;
            }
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
            window.NavigateTo(typeof(FavoritesPage));
            Save(window, "favorites");
            window.NavigateTo(typeof(DisplaysPage));
            // Sample hardware keeps device names and display details out of Store captures.
            Pump();
            var displays = (DisplaysPage)window.CurrentPage!;
            ((TextBlock)displays.FindName("DisplaysCountText")).Text = "2 displays detected";
            ((ItemsControl)displays.FindName("DisplaysList")).ItemsSource = new[]
            {
                new DisplayViewModel { DisplayName = "Display 1", PrimaryVisibility = Visibility.Visible,
                    SpecsString = "2560 × 1440  ·  144 Hz  ·  125%", ActiveWallpaperString = "Silk Current" },
                new DisplayViewModel { DisplayName = "Display 2", SpecsString = "1920 × 1080  ·  60 Hz  ·  100%",
                    ActiveWallpaperString = "Violet Hour" }
            };
            Save(window, "displays");
            window.NavigateTo(typeof(WidgetsPage));
            Save(window, "widgets");
            var page = (WidgetsPage)window.CurrentPage!;
            page.OpenEditor(WidgetKind.Clock);
            var choices = (UniformGrid)page.FindName("StyleChoices");
            ((Button)choices.Children[(int)ClockLayout.Stacked]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Save(window, "clock");
            app.SettingsService.Settings.Widgets.DayFontMode = 18;
            app.SettingsService.Settings.Widgets.Design(WidgetKind.Day).Font = "system:Segoe Fluent Icons";
            page.OpenEditor(WidgetKind.Day);
            var fontStatus = (TextBlock)page.FindName("FontStatus");
            if (!fontStatus.Text.Contains("Using Bruno Ace"))
                throw new InvalidOperationException("Saved icon font did not fall back to the selected preset.");
            app.SettingsService.Settings.Widgets.Design(WidgetKind.Day).Font = "";
            page.OpenEditor(WidgetKind.Day);
            ((ComboBox)page.FindName("FontCategory")).SelectedItem = "Futuristic";
            Save(window, "typefaces");
            var editorScroll = (ScrollViewer)page.FindName("Scroll");
            var typography = (FrameworkElement)page.FindName("Typography");
            editorScroll.ScrollToVerticalOffset(typography.TranslatePoint(new Point(), editorScroll).Y);
            Save(window, "lettering");
            page.OpenEditor(WidgetKind.Focus);
            window.UpdateLayout();
            editorScroll.ScrollToEnd();
            Save(window, "placement");
            CheckEditorText(page, dark: true);
            ThemeService.ApplyTheme("Light");
            Pump();
            CheckEditorText(page, dark: false);
            ThemeService.ApplyTheme("Dark");
            // Exercise every editor at the smallest supported window size as well.
            window.Width = 720;
            window.Height = 560;
            foreach (bool dark in new[] { true, false })
            {
                ThemeService.ApplyTheme(dark ? "Dark" : "Light");
                Pump();
                foreach (var kind in Enum.GetValues<WidgetKind>())
                {
                    page.OpenEditor(kind);
                    window.UpdateLayout();
                    CheckEditorText(page, dark);
                    var placement = (Panel)page.FindName("Placement");
                    var dimensions = placement.Children.OfType<DockPanel>()
                        .SelectMany(row => row.Children.OfType<DockPanel>())
                        .SelectMany(box => box.Children.OfType<Slider>()).ToArray();
                    if (dimensions.Length != (kind is WidgetKind.Media or WidgetKind.Notes ? 2 : 1))
                        throw new InvalidOperationException($"Unexpected size controls for {kind}.");
                    if (kind == WidgetKind.Clock)
                    {
                        var size = dimensions.Single();
                        var clock = app.SettingsService.Settings.Widgets.Design(kind);
                        double previous = size.Value;
                        size.Value = 135;
                        if (Math.Abs(clock.Scale - 1.35) > .001) throw new InvalidOperationException("Clock size did not update.");
                        size.Value = previous;
                    }
                    if (page.FindName("Scroll") is not ScrollViewer scroll ||
                        scroll.ExtentWidth > scroll.ViewportWidth + 1)
                        throw new InvalidOperationException($"Unexpected editor overflow for {kind}.");
                }
            }
            ThemeService.ApplyTheme("Dark");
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
            window.NavigateTo(typeof(KeybindsPage));
            Save(window, "keybinds");
            ThemeService.ApplyTheme("Light");
            window.NavigateTo(typeof(SettingsPage));
            Save(window, "settings");
            window.ReleaseUiResources();
            app.WidgetService.Dispose();
            Pump();
        }
        finally { folder.Delete(recursive: true); }
    }

    private static void CheckEditorText(WidgetsPage page, bool dark)
    {
        // Plain WPF TextBlocks can inherit black even under a dark WPF UI theme.
        static IEnumerable<TextBlock> Labels(Panel panel)
        {
            foreach (UIElement element in panel.Children)
            {
                if (element is TextBlock block) yield return block;
                if (element is Panel child)
                    foreach (var label in Labels(child)) yield return label;
            }
        }

        var labels = new[] { "ToolOptions", "Advanced", "Placement" }
            .SelectMany(name => Labels((Panel)page.FindName(name))).ToArray();
        if (!labels.Any(t => t.Text == "Lock position"))
            throw new InvalidOperationException("Missing position controls.");
        foreach (var label in labels)
        {
            if (label.Foreground is not SolidColorBrush brush || brush.Color.A < 160 ||
                (brush.Color.R + brush.Color.G + brush.Color.B > 3 * 128) != dark)
                throw new InvalidOperationException($"Unreadable editor text: {label.Text} ({label.Foreground}).");
        }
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
