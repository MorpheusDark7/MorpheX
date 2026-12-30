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
using MorpheX.Views;

namespace MorpheX.Smoke;

// This isolated shell never starts the tray, opens a wallpaper host or reads a desktop profile.
internal sealed class StoreScreenshots(string folder) : App(folder)
{
    protected override void OnStartup(StartupEventArgs e) { }

    private static void Pump() =>
        System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    internal static StoreScreenshots CreateShell(string directory)
    {
        var app = new StoreScreenshots(directory) { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        // Load the source dictionary on the test Application without starting App.xaml.
        var document = System.Xml.Linq.XDocument.Load("src/MorpheX/App.xaml");
        var root = document.Root!;
        var resources = root.Elements().Single().Elements().Single();
        foreach (var ns in root.Attributes().Where(a => a.IsNamespaceDeclaration))
            resources.SetAttributeValue(ns.Name, ns.Value);
        System.Reflection.Assembly.Load("Wpf.Ui");
        app.Resources = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(resources.ToString());
        Pump();
        return app;
    }

    // Supply a local uppercase-only OTF or TTF. No third-party fixture is redistributed.
    public static void CheckDisplayFont(string path)
    {
        var folder = Directory.CreateTempSubdirectory("MorpheX-Font-");
        string? previous = null;
        try
        {
            var app = CreateShell(folder.FullName);
            previous = WidgetFonts.Folder;
            WidgetFonts.Folder = Path.Combine(folder.FullName, "Typefaces");
            var root = app.SettingsService.Settings.Widgets;
            using var defer = app.SettingsService.DeferSavesForProfileTransition();
            app.ProfileService = new ProfileService(app.SettingsService);
            using var widgets = app.WidgetService = new WidgetService(root);
            using var wallpapers = app.WallpaperService = new WallpaperService(app.MonitorService, app.SettingsService,
                new WallpaperProviderFactory(), app.LibraryService);
            var window = new MainWindow { ShowActivated = false, ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = -8000 };
            window.Show();
            Pump();
            window.NavigateTo(typeof(WidgetsPage));
            Pump();
            var page = (WidgetsPage)window.CurrentPage!;
            var list = (ListBox)page.FindName("FontList");
            var status = (TextBlock)page.FindName("FontStatus");
            var typography = (FrameworkElement)page.FindName("Typography");
            using var playback = app.PlaybackService = new PlaybackService(wallpapers, app.MonitorService, app.SettingsService);
            using var playlist = app.PlaylistService = new PlaylistService(wallpapers, app.LibraryService, app.MonitorService, app.SettingsService, playback);
            using var tray = new TrayMenu(app);
            var dir = Directory.CreateDirectory("dist/font-review");
            void Capture(string name)
            {
                var scroll = (ScrollViewer)page.FindName("Scroll");
                window.UpdateLayout();
                Pump();
                if (name.EndsWith("-colors"))
                {
                    page.ShowMore(true);
                    var background = page.SectionToggle("Background");
                    if (background.IsChecked != true) ((System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(background)).Toggle();
                    window.UpdateLayout();
                    scroll.ScrollToVerticalOffset(scroll.VerticalOffset + background.TranslatePoint(new Point(), scroll).Y - page.Pinned.ActualHeight - 10);
                }
                else if (name.EndsWith("-stats") || name.EndsWith("-weather")) scroll.ScrollToTop();
                else if (scroll.IsVisible)
                    scroll.ScrollToVerticalOffset(scroll.VerticalOffset + typography.TranslatePoint(new Point(), scroll).Y - page.Pinned.ActualHeight - 10);
                for (int i = 0; i < 24; i++) { Pump(); Thread.Sleep(18); }
                window.UpdateLayout();
                var image = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                image.Render(window);
                var png = new PngBitmapEncoder();
                png.Frames.Add(BitmapFrame.Create(image));
                using var file = File.Create(Path.Combine(dir.FullName, name + ".png"));
                png.Save(file);
            }
            foreach (var theme in new[] { "Dark", "Light" })
            {
                ThemeService.ApplyTheme(theme);
                window.Width = theme == "Dark" ? 720 : 1152;
                window.Height = 680;
                Pump();
                page.OpenEditor(WidgetKind.Clock);
                var saved = root.Design(WidgetKind.Clock).Font;
                page.ImportFont(path);
                if (!status.Text.Contains("Clock needs") || root.Design(WidgetKind.Clock).Font != saved)
                    throw new InvalidOperationException("An incomplete clock font changed the clock.");
                Capture(theme + "-clock");
                page.OpenEditor(WidgetKind.Day);
                page.ImportFont(path);
                Pump();
                var key = root.Design(WidgetKind.Day).Font;
                if (!key.StartsWith("local:") || list.Items.Count != 1 ||
                    WidgetFonts.Browse(WidgetKind.Clock).Any(f => f.Key == key) ||
                    !WidgetFonts.Browse(WidgetKind.Quote).Any(f => f.Key == key))
                    throw new InvalidOperationException("Incorrect font import or list filtering. " + status.Text);
                var fallback = new FontFamily("Segoe UI");
                if (WidgetFonts.Face(key, fallback, true) != fallback || WidgetFonts.Face(key, fallback) == fallback)
                    throw new InvalidOperationException("Incorrect cached font fallback.");
                root.DayUseCustomText = true;
                root.DayCustomText = "Friday";
                var letters = new StackPanel();
                DayWidget.DrawLetters(letters, root);
                if (string.Concat(letters.Children.OfType<TextBlock>().Select(b => b.Text)) != "FRIDAY" ||
                    root.DayCustomText != "Friday")
                    throw new InvalidOperationException("Uppercase-only font changed saved text or lost letters.");
                Capture(theme + "-day");
                ((Button)page.FindName("ChooseFont")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                ((ComboBox)page.FindName("FontCategory")).SelectedItem = "Imported";
                window.UpdateLayout();
                Pump();
                var star = FindStar(list) ?? throw new InvalidOperationException("Missing favorite control.");
                if (star.ActualHeight < 32 || !star.Focusable) throw new InvalidOperationException("Clipped favorite control.");
                star.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
                if (FindStar(list)?.IsChecked != root.FavoriteFonts.Contains(key))
                    throw new InvalidOperationException("Favorite state did not refresh.");
                Capture(theme + "-favorite");
                if (page.Scroll.IsVisible || !list.IsVisible) throw new InvalidOperationException("Nested editor scroll.");
                page.FontCategory.SelectedIndex = 0;
                page.FontSearch.Text = "Orbitron";
                list.SelectedIndex = 0;
                page.ApplyFont.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Pump();
                if (!page.Scroll.IsVisible || list.IsVisible || root.DayFontMode != 10)
                    throw new InvalidOperationException("Font chooser did not commit and close.");
                root.SysMonShowBackground = true;
                root.Design(WidgetKind.SystemMonitor).PanelColor = "#282E47";
                page.OpenEditor(WidgetKind.SystemMonitor);
                Capture(theme + "-stats");
                Capture(theme + "-colors");
                foreach (var kind in Enum.GetValues<WidgetKind>())
                {
                    page.OpenEditor(kind);
                    window.UpdateLayout();
                    if (kind == WidgetKind.Clock) continue;
                    var options = page.StyleOptions.Children.OfType<UniformGrid>().Single();
                    foreach (Button option in options.Children) option.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    ((Button)options.Children[0]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                }
                page.OpenEditor(WidgetKind.Weather);
                Capture(theme + "-weather");
                tray.Populate();
                tray.Items["Audio"]!.PerformClick();
                tray.Items["Pause"]!.PerformClick();
                tray.Populate();
                if (tray.Items["Header"]!.Text?.Contains("MorpheX Live   v") != true ||
                    playback.IsManuallyPaused != (theme == "Dark") ||
                    app.SettingsService.Settings.Audio.Enabled != (theme == "Dark"))
                    throw new InvalidOperationException("Tray state out of sync.");
                tray.PerformLayout();
                tray.Size = tray.GetPreferredSize(System.Drawing.Size.Empty);
                using var bitmap = new System.Drawing.Bitmap(tray.Width, tray.Height);
                tray.DrawToBitmap(bitmap, new System.Drawing.Rectangle(0, 0, tray.Width, tray.Height));
                bitmap.Save(Path.Combine(dir.FullName, theme + "-tray.png"), System.Drawing.Imaging.ImageFormat.Png);
            }
            Console.WriteLine("Display font import, clock fallback and favorites passed.");
            window.Hide();
        }
        finally
        {
            if (previous != null) WidgetFonts.Folder = previous;
            folder.Delete(recursive: true);
        }

        static ToggleButton? FindStar(DependencyObject parent)
        {
            if (parent is ToggleButton star && Equals(star.ToolTip, "Toggle favorite")) return star;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
                if (FindStar(VisualTreeHelper.GetChild(parent, i)) is { } child) return child;
            return null;
        }
    }

    public static void CheckStartup()
    {
        var folder = Directory.CreateTempSubdirectory("MorpheX-Startup-");
        try
        {
            var app = CreateShell(folder.FullName);
            using var wallpapers = app.WallpaperService = new WallpaperService(app.MonitorService, app.SettingsService,
                new WallpaperProviderFactory(), app.LibraryService);
            using var playback = app.PlaybackService = new PlaybackService(wallpapers, app.MonitorService, app.SettingsService);
            using var playlist = app.PlaylistService = new PlaylistService(wallpapers, app.LibraryService,
                app.MonitorService, app.SettingsService, playback);
            using var defer = app.SettingsService.DeferSavesForProfileTransition();
            foreach (string theme in new[] { "Light", "Dark" })
            {
                ThemeService.ApplyTheme(theme);
                var splash = new SplashWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = -8000 };
                splash.Report("Loading preferences", 0.12);
                splash.Show();
                Pump();
                if (!splash.StatusText.IsVisible || splash.StatusText.Opacity < 1 ||
                    (!SystemParameters.HighContrast && splash.Landscape.Background is not LinearGradientBrush || !splash.Brand.IsVisible))
                    throw new InvalidOperationException("Startup content missing on the first frame.");
                splash.Report("Restoring widgets and shortcuts", 0.85);
                // Advance WPF's animation clock without blocking the dispatcher.
                var clock = System.Diagnostics.Stopwatch.StartNew();
                while (Math.Abs(splash.ProgressScale.ScaleX - .85) > .001 && clock.ElapsedMilliseconds < 1200)
                {
                    Pump();
                    Thread.Sleep(10);
                }
                if (Math.Abs(splash.ProgressScale.ScaleX - .85) > .001)
                    throw new InvalidOperationException($"Startup progress stalled at {splash.ProgressScale.ScaleX}.");

                var preview = new RenderTargetBitmap(480, 252, 96, 96, PixelFormats.Pbgra32);
                preview.Render(splash);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(preview));
                Directory.CreateDirectory("dist/startup-review");
                using (var file = File.Create($"dist/startup-review/{theme}.png")) encoder.Save(file);

                var page = new SettingsPage();
                var window = new Window
                {
                    Content = page, Width = 575, Height = 500, ShowInTaskbar = false,
                    ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -8000, Top = -8000
                };
                window.Show();
                splash.Close();
                Pump();
                if (page.ResetAppButton.Content as string != "Reset app" ||
                    page.ResetAppButton.Appearance != Wpf.Ui.Controls.ControlAppearance.Danger)
                    throw new InvalidOperationException("Reset button must be clearly labeled and red.");
                if (page.FindName("Autosave") != null || page.FindName("ProfileHint") != null)
                    throw new InvalidOperationException("Profile controls belong on Desktop Profiles.");
                if (page.RotationOptions.IsVisible || page.FindName("ScalingModeCombo") != null)
                    throw new InvalidOperationException("Inactive playlist or duplicate scaling controls.");
                page.PlaylistEnabledToggle.IsChecked = true;
                Pump();
                if (!page.PlaylistIntervalCombo.IsVisible || !page.PlaylistIntervalCombo.Focusable)
                    throw new InvalidOperationException("Missing rotation settings.");
                page.PlaylistEnabledToggle.IsChecked = false;
                Pump();
                if (page.RotationOptions.IsVisible) throw new InvalidOperationException("Playlist failed to collapse.");
                var reset = new ResetDialog(window) { ShowActivated = false,
                    WindowStartupLocation = WindowStartupLocation.Manual, Left = -8000, Top = -8000 };
                reset.Show();
                Pump();
                reset.HoldButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                if (!reset.IsVisible || reset.HoldProgress.Value != 0 || !reset.HoldButton.Focusable ||
                    reset.ActualHeight > window.ActualHeight || reset.ActualWidth > window.ActualWidth)
                    throw new InvalidOperationException("Reset confirmation bypassed or clipped.");
                SystemCommands.CloseWindowCommand.Execute(null, reset);
                Pump();
                page.ShowUpdateCard(new UpdateInfo
                {
                    Version = new Version(2, 3, 4), TagName = "v2.3.4", Title = "Example",
                    FileSizeBytes = 101569866, FileName = "Example.exe", DownloadUrl = "https://example.invalid/Example.exe"
                });
                Pump();
                if (!page.InstallUpdateBtn.IsVisible || !page.InstallUpdateBtn.Focusable ||
                    page.InstallUpdateBtn.Content?.ToString() != "Download and install" ||
                    !page.UpdateDescText.Text.Contains("Version 2.3.4") ||
                    page.UpdateDescText.TranslatePoint(new Point(page.UpdateDescText.ActualWidth, 0), page.InstallUpdateBtn).X > 0)
                    throw new InvalidOperationException("The compact update prompt is missing or overlaps the button.");
                var displays = new DisplaysPage();
                window.Content = displays;
                Pump();
                if (displays.DisplaysList.Items.Cast<DisplayViewModel>().Any(d => d.ShowScaling != (displays.DisplaysList.Items.Count > 1)))
                    throw new InvalidOperationException("Redundant per-display scaling.");
                window.Close();
                Pump();
                Console.WriteLine($"Checked startup and compact update controls in {theme} mode.");
            }
            app.MonitorService.Dispose();
        }
        finally { folder.Delete(recursive: true); }
    }

    public static void Capture(string? reviewFolder = null)
    {
        if (!File.Exists("MorpheX.slnx")) throw new InvalidOperationException("Run from the project root.");
        var folder = Directory.CreateTempSubdirectory("MorpheX-Captures-");
        try
        {
            var app = CreateShell(folder.FullName);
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
            var libraryPage = (LibraryPage)window.CurrentPage!;
            var first = app.LibraryService.Wallpapers[0];
            string source = first.SourcePath;
            first.SourcePath = "demo.jpg";
            libraryPage.RefreshWallpaperList();
            if (libraryPage.WallpaperGrid.Items.Count != 2)
                throw new InvalidOperationException("Personal and built-in items were not separated.");
            first.SourcePath = source;
            libraryPage.RefreshWallpaperList();
            if (libraryPage.WallpaperGrid.Items.Count != 1)
                throw new InvalidOperationException("Empty library section was retained.");
            var sample = app.LibraryService.Wallpapers.First(w => w.Type == WallpaperType.Video);
            var details = new WallpaperInfo
            {
                Name = sample.Name, Width = sample.Width, Height = sample.Height, Type = sample.Type,
                Duration = sample.Duration, ThumbnailPath = sample.ThumbnailPath, FileSize = sample.FileSize,
                SourcePath = Path.GetFileName(sample.SourcePath), Id = "Sample video", Tags = ["Motion", "Abstract"]
            };
            Save(window, "wallpaper-details", new WallpaperInfoDialog(details));
            Save(window, "optimize-video", new OptimizeDialog(details, new VideoSize(1920, 1080, 24, 1), false));
            Save(window, "choose-display", MonitorPickerHelper.BuildMonitorPicker(
            [
                new MonitorInfo { DisplayName = "Display 1", Bounds = new(0, 0, 2560, 1440), RefreshRate = 144, IsPrimary = true },
                new MonitorInfo { DisplayName = "Display 2", Bounds = new(2560, 0, 1920, 1080) }
            ], details));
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
            // Fit complete control groups into each 16:9 capture without altering the live layout.
            window.Width = 1184;
            window.Height = 666;
            Save(window, "displays");
            var widgets = app.SettingsService.Settings.Widgets;
            widgets.ClockEnabled = widgets.DayEnabled = widgets.CalendarEnabled = true;
            widgets.Enable(WidgetKind.Focus, true);
            window.NavigateTo(typeof(WidgetsPage));
            window.Width = 1248;
            window.Height = 702;
            Save(window, "widgets");
            var page = (WidgetsPage)window.CurrentPage!;
            widgets.Copies.Add(new WidgetCopy(WidgetKind.Clock, widgets.Snapshot(false)));
            window.NavigateTo(typeof(FavoritesPage));
            Pump();
            window.NavigateTo(typeof(WidgetsPage));
            Pump();
            page.FilterOn.IsChecked = true;
            window.Width = 1296;
            window.Height = 729;
            Save(window, "widgets-on");
            if (page.DesktopGallery.IsVisible || !page.CopiesPanel.IsVisible ||
                page.ToolsGallery.Children.Cast<UIElement>().Count(c => c.IsVisible) != 1)
                throw new InvalidOperationException("Enabled filter mixed widget states.");
            Save(window, "clear-widgets", new ModernDialogWindow("Widgets", "Clear all widgets?",
                "Turn off every widget and copy in “Evening”? Your notes, positions and styles will be kept.",
                "Clear all", "Cancel", ModernDialogIcon.Warning));
            page.FilterOff.IsChecked = true;
            Pump();
            if (page.TimeGallery.IsVisible || page.CopiesPanel.IsVisible || !page.DesktopGallery.IsVisible)
                throw new InvalidOperationException("Off filter mixed widget states.");
            page.FilterAll.IsChecked = true;
            app.WidgetService.ClearAll();
            widgets.Copies.Clear();
            page.OpenEditor(WidgetKind.Clock);
            var choices = (UniformGrid)page.FindName("StyleChoices");
            ((Button)choices.Children[(int)ClockLayout.Stacked]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.Width = 1280;
            window.Height = 720;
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
            window.Width = 1152;
            window.Height = 648;
            ((Button)page.FindName("ChooseFont")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            ((ComboBox)page.FindName("FontCategory")).SelectedItem = "Futuristic";
            Save(window, "typefaces");
            page.OpenEditor(WidgetKind.Day);
            var editorScroll = (ScrollViewer)page.FindName("Scroll");
            page.ShowMore(true);
            var lettering = page.SectionToggle("Text");
            lettering.IsChecked = true;
            window.UpdateLayout();
            editorScroll.ScrollToVerticalOffset(editorScroll.VerticalOffset + lettering.TranslatePoint(new Point(), editorScroll).Y - page.Pinned.ActualHeight - 8);
            Save(window, "lettering");
            window.Width = 1280;
            window.Height = 720;
            page.OpenEditor(WidgetKind.Focus);
            page.ShowMore(true);
            page.SectionToggle("Position").IsChecked = true;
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
                    page.ShowMore(false);
                    window.UpdateLayout();
                    bool resizable = kind is WidgetKind.Media or WidgetKind.Notes;
                    int basics = 1 + (page.Typography.IsVisible ? 1 : 0) + page.Basics.Children.Cast<UIElement>().Count(row => row.IsVisible);
                    if (basics > 8 || page.MoreOptions.IsVisible || !page.MoreButton.IsVisible)
                        throw new InvalidOperationException($"{kind} opens with {basics} options.");
                    page.Scroll.ScrollToEnd();
                    window.UpdateLayout();
                    page.MoreButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    window.UpdateLayout();
                    Pump();
                    double button = page.MoreButton.TranslatePoint(new Point(), page.Scroll).Y;
                    if (!page.MoreOptions.IsVisible || button < page.Pinned.ActualHeight - 1 || button > page.Scroll.ViewportHeight)
                        throw new InvalidOperationException($"More options moved out of view for {kind}: {button:0} of {page.Scroll.ViewportHeight:0}, preview {page.Pinned.ActualHeight:0}.");
                    var position = page.SectionToggle(resizable ? "Size and position" : "Position");
                    position.IsChecked = false;
                    if (page.Placement.IsVisible) throw new InvalidOperationException("Position did not collapse.");
                    position.IsChecked = true;
                    window.UpdateLayout();
                    if (!page.Placement.IsVisible || !position.Focusable || !page.PositionLock.Focusable ||
                        !page.ClickThrough.Focusable) throw new InvalidOperationException("Inaccessible quick controls.");
                    page.Scroll.ScrollToEnd();
                    window.UpdateLayout();
                    Pump();
                    double top = page.Backdrop.TranslatePoint(new Point(), page.Scroll).Y;
                    if (page.Scroll.VerticalOffset <= 0 || Math.Abs(page.Pinned.TranslatePoint(new Point(), page.Scroll).Y) > 2 ||
                        top < 0 || top > 16 || page.Backdrop.ActualHeight < 100 || page.Preview.ActualHeight <= 0)
                        throw new InvalidOperationException($"The preview scrolled away for {kind}.");
                    if (page.Pinned.ActualHeight > page.Scroll.ViewportHeight * .62 ||
                        page.Placement.Children[^1].TranslatePoint(new Point(), page.Scroll).Y < page.Pinned.ActualHeight)
                        throw new InvalidOperationException($"The preview covers the options for {kind}.");
                    // Shift+Tab can reach a control that is scrolled behind the preview.
                    page.MoreButton.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(
                        System.Windows.Input.Keyboard.PrimaryDevice, 0, null, page.MoreButton)
                        { RoutedEvent = System.Windows.Input.Keyboard.GotKeyboardFocusEvent });
                    window.UpdateLayout();
                    if (page.MoreButton.TranslatePoint(new Point(), page.Scroll).Y < page.Pinned.ActualHeight)
                        throw new InvalidOperationException($"Keyboard focus is hidden behind the preview for {kind}.");
                    page.Scroll.ScrollToEnd();
                    window.UpdateLayout();
                    CheckEditorText(page, dark);
                    var dimensions = (resizable ? page.Placement : page.Basics).Children.OfType<DockPanel>()
                        .SelectMany(row => row.Children.OfType<DockPanel>())
                        .SelectMany(box => box.Children.OfType<Slider>())
                        .Where(s => resizable || System.Windows.Automation.AutomationProperties.GetName(s) == "Widget size (%)").ToArray();
                    if (dimensions.Length != (resizable ? 2 : 1))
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
            CheckInactivePreviews(app, page, widgets);
            var original = widgets.Design(WidgetKind.Clock);
            original.Locked = true;
            original.PanelColor = "#552211";
            var testCopy = new WidgetCopy(WidgetKind.Clock, widgets.Snapshot(false));
            widgets.Copies.Add(testCopy);
            page.OpenEditor(WidgetKind.Clock, testCopy);
            page.PositionLock.IsChecked = false;
            page.PositionLock.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            page.ClickThrough.IsChecked = true;
            page.ClickThrough.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            page.ResetSection("Background");
            var copyDesign = testCopy.Options.Design(WidgetKind.Clock);
            if (copyDesign.Locked || !copyDesign.PassThrough || copyDesign.PanelColor.Length != 0 ||
                !original.Locked || original.PassThrough || original.PanelColor != "#552211")
                throw new InvalidOperationException("Quick controls or section reset leaked to the original.");
            CheckBasicOptions(page, testCopy);
            widgets.Copies.Clear();
            ThemeService.ApplyTheme("Dark");
            window.Width = 1376;
            window.Height = 774;
            using var holdFixture = app.SettingsService.DeferSavesForProfileTransition();
            widgets.CopyFrom(profile.Widgets);
            widgets.ClockEnabled = widgets.DayEnabled = true;
            widgets.Design(WidgetKind.Clock).Layout = ClockLayout.Stacked;
            app.SettingsService.Settings.MonitorAssignments = new()
            {
                ["sample1"] = new() { WallpaperId = "silk" }, ["sample2"] = new() { WallpaperId = "violet" }
            };
            profile.Capture(app.SettingsService.Settings);
            var work = new DesktopProfile { Name = "Deep work" };
            work.Widgets.Enable(WidgetKind.Tasks, true);
            work.Widgets.Enable(WidgetKind.Focus, true);
            work.Widgets.CalendarEnabled = true;
            app.SettingsService.Settings.Profiles.Add(work);
            app.SettingsService.Settings.Profiles.Add(new DesktopProfile { Name = "Weekend" });
            window.NavigateTo(typeof(ProfilesPage));
            Save(window, "profiles");
            Save(window, "new-profile", new ProfileNameDialog("Studio"));
            ThemeService.ApplyTheme("Light");
            Save(window, "profile-saved", new ModernDialogWindow("Desktop profiles", "Profile saved",
                "Your widgets, wallpapers and settings were saved to “Evening”.", icon: ModernDialogIcon.Success));
            ThemeService.ApplyTheme("Dark");
            window.NavigateTo(typeof(EffectsPage));
            Save(window, "effects");
            window.Width = 1408;
            window.Height = 792;
            window.NavigateTo(typeof(KeybindsPage));
            Save(window, "keybinds");
            window.Width = 1392;
            window.Height = 783;
            ThemeService.ApplyTheme("Light");
            window.NavigateTo(typeof(SettingsPage));
            Save(window, "settings");
            var general = (SettingsPage)window.CurrentPage!;
            window.Width = 1264;
            window.Height = 711;
            ((ScrollViewer)general.Content).ScrollToEnd();
            Save(window, "about");
            window.Width = 1200;
            window.Height = 675;
            window.NavigateTo(typeof(PerformancePage));
            Save(window, "performance");
            window.Width = 720;
            window.Height = 560;
            foreach (var theme in new[] { "Dark", "Light" })
            {
                ThemeService.ApplyTheme(theme);
                foreach (var type in new[] { typeof(WidgetsPage), typeof(SettingsPage), typeof(PerformancePage), typeof(ProfilesPage) })
                {
                    window.NavigateTo(type);
                    Pump();
                    window.UpdateLayout();
                    if (window.CurrentPage!.Content is ScrollViewer view && view.ExtentWidth > view.ViewportWidth + 1)
                        throw new InvalidOperationException($"Compact layout overflow in {type}.");
                }
                foreach (var dialog in new DialogWindow[] { new ProfileNameDialog("Test"), new ProfileNameDialog("Test", ProfileAction.Copy),
                    new ProfileNameDialog("Test", ProfileAction.Rename), new CustomTextInputDialog("Friday"), new WallpaperInfoDialog(details) })
                {
                    dialog.Owner = window;
                    dialog.WindowStartupLocation = WindowStartupLocation.Manual;
                    dialog.Left = dialog.Top = -8000;
                    dialog.ShowActivated = false;
                    dialog.Show();
                    Pump();
                    if (dialog.ActualHeight > window.ActualHeight || dialog.ActualWidth > window.ActualWidth ||
                        dialog.ActualHeight < 100 || !SystemCommands.CloseWindowCommand.CanExecute(null, dialog))
                        throw new InvalidOperationException($"Check sizing or keyboard dismissal of {dialog.Title}.");
                    SystemCommands.CloseWindowCommand.Execute(null, dialog);
                    Pump();
                    if (dialog.IsVisible || window.DialogShade.IsVisible)
                        throw new InvalidOperationException($"Failed to dismiss {dialog.Title}.");
                }
            }
            window.HideToTray();
            app.WidgetService.Dispose();
            Pump();
        }
        finally { folder.Delete(recursive: true); }
    }

    private static void CheckBasicOptions(WidgetsPage page, WidgetCopy copy)
    {
        ComboBox Colors() => page.Basics.Children.OfType<DockPanel>().SelectMany(row => row.Children.OfType<ComboBox>())
            .Single(box => System.Windows.Automation.AutomationProperties.GetName(box) == "Color");
        var options = copy.Options;
        var design = options.Design(WidgetKind.Clock);
        foreach (bool contrast in new[] { false, true })
        {
            design.Ink = "#123456";
            design.AutoContrast = contrast;
            page.OpenEditor(WidgetKind.Clock, copy);
            var colors = Colors();
            int last = colors.Items.Count - 1;
            if (((WidgetSwatch)colors.SelectedItem).Label != (contrast ? "Match wallpaper" : "Custom") || colors.SelectedIndex != last)
                throw new InvalidOperationException("The color list hides a custom color.");
            colors.SelectedIndex = 2;
            Pump();
            if (design.Ink != "" || design.AutoContrast || options.ClockColorMode != 2 || colors.SelectedIndex != 2 || colors.Items.Count != last)
                throw new InvalidOperationException("A palette color did not replace the custom color.");
        }

        design.Scale = 1.5;
        design.Items = "Keep this";
        design.Locked = true;
        options.ClockShowSeconds = !new WidgetSettings().ClockShowSeconds;
        page.ResetSection("Basics");
        if (design.Scale != 1.5 || design.Items != "Keep this" || options.ClockColorMode != new WidgetSettings().ClockColorMode ||
            options.ClockShowSeconds != new WidgetSettings().ClockShowSeconds)
            throw new InvalidOperationException("Resetting basic options changed a locked size or typed content.");
        page.OpenEditor(WidgetKind.Clock, copy);
        var size = page.Basics.Children.OfType<DockPanel>().Single(row => row.Children.OfType<TextBlock>().First().Text == "Widget size (%)");
        if (size.IsEnabled) throw new InvalidOperationException("A locked widget can still be resized in the editor.");
        design.Locked = false;
        page.ResetSection("Basics");
        if (design.Scale == 1.5) throw new InvalidOperationException("Resetting basic options kept the size.");
    }

    private static void CheckInactivePreviews(StoreScreenshots app, WidgetsPage page, WidgetSettings widgets)
    {
        var before = app.Windows.Count;
        byte[] Pixels()
        {
            page.Scroll.ScrollToTop();
            page.UpdateLayout();
            Pump();
            var drawing = new DrawingVisual();
            using (var context = drawing.RenderOpen())
                context.DrawRectangle(new VisualBrush(page.Preview) { Stretch = Stretch.Uniform }, null, new Rect(0, 0, 320, 160));
            var image = new RenderTargetBitmap(320, 160, 96, 96, PixelFormats.Pbgra32);
            image.Render(drawing);
            var pixels = new byte[320 * 160 * 4];
            image.CopyPixels(pixels, 320 * 4, 0);
            return pixels;
        }

        foreach (var kind in Enum.GetValues<WidgetKind>())
        {
            page.OpenEditor(kind);
            var styles = kind == WidgetKind.Clock ? page.StyleChoices :
                page.StyleOptions.Children.OfType<UniformGrid>().Single();
            ((Button)styles.Children[0]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var initial = Pixels();
            ((Button)styles.Children[1]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var changed = Pixels();
            if (!initial.Any(b => b != 0) || !changed.Any(b => b != 0) || initial.SequenceEqual(changed))
                throw new InvalidOperationException($"Inactive {kind} preview did not visibly change with style.");
            if (widgets.Enabled(kind) || app.Windows.Count != before || app.WidgetService.Frames.Count != 0 ||
                page.MoveButton.IsVisible || page.CenterButton.IsVisible)
                throw new InvalidOperationException($"Editing {kind} activated desktop controls or opened a window.");
            if (kind == WidgetKind.Weather && !page.WeatherSearchBtn.IsEnabled)
                throw new InvalidOperationException("Weather setup requires an active desktop widget.");
        }
        Console.WriteLine("Verified all 15 previews change visually without opening desktop widgets.");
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

        var labels = new[] { "EditorSections", "Basics", "Advanced", "Placement" }
            .SelectMany(name => Labels((Panel)page.FindName(name))).ToArray();
        if (!page.PositionLock.IsVisible || !page.ClickThrough.IsVisible || !labels.Any(t => t.Text == "Move together by group"))
            throw new InvalidOperationException("Missing position controls.");
        foreach (var label in labels)
        {
            if (label.Foreground is not SolidColorBrush brush || brush.Color.A < 160 ||
                (brush.Color.R + brush.Color.G + brush.Color.B > 3 * 128) != dark)
                throw new InvalidOperationException($"Unreadable editor text: {label.Text} ({label.Foreground}).");
        }
    }

    private static void Save(Window window, string name, Window? dialog = null)
    {
        if (dialog != null)
        {
            dialog.Owner = window;
            dialog.WindowStartupLocation = WindowStartupLocation.Manual;
            dialog.Left = dialog.Top = -8000;
            dialog.ShowActivated = false;
            dialog.Show();
        }
        // Allow navigation, image decode and the entrance transition to finish.
        for (int i = 0; i < 30; i++) { Pump(); Thread.Sleep(12); }
        window.UpdateLayout();
        if (window.ActualWidth != window.Width || window.ActualHeight != window.Height ||
            window.ActualWidth * 9 != window.ActualHeight * 16)
            throw new InvalidOperationException("Unexpected window size.");
        double dpi = 96 * 1920 / window.ActualWidth;
        var image = new RenderTargetBitmap(1920, 1080, dpi, dpi, PixelFormats.Pbgra32);
        image.Render(window);
        if (dialog != null)
        {
            var overlay = new DrawingVisual();
            using (var context = overlay.RenderOpen())
            {
                var bounds = new Rect(0, 0, dialog.ActualWidth, dialog.ActualHeight);
                var brush = new VisualBrush(dialog) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = bounds };
                bounds.Offset(Math.Round((window.ActualWidth - bounds.Width) / 2), Math.Round((window.ActualHeight - bounds.Height) / 2));
                context.DrawRectangle(brush, null, bounds);
            }
            image.Render(overlay);
            dialog.Close();
            Pump();
        }
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        Directory.CreateDirectory("docs/images");
        using var file = File.Create(Path.Combine("docs", "images", name + ".png"));
        png.Save(file);
        Console.WriteLine($"Saved {name}.png");
    }
}
