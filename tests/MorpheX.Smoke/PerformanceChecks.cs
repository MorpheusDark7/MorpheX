using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MorpheX.Core.Models;
using MorpheX.Core.Providers;
using MorpheX.Core.Services;
using MorpheX.Services;
using MorpheX.Views;

namespace MorpheX.Smoke;

internal static class PerformanceChecks
{
    private static void Capture(Window window, string name)
    {
        PlaybackChecks.Wait(320);
        window.UpdateLayout();
        var image = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(window);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output = File.Create(Path.Combine("dist", "performance-review", name + ".png"));
        encoder.Save(output);
    }

    internal static void Run()
    {
        Directory.CreateDirectory("dist/performance-review");
        var folder = Directory.CreateTempSubdirectory("MorpheX-Performance-");
        try
        {
            var app = StoreScreenshots.CreateShell(folder.FullName);
            using var defer = app.SettingsService.DeferSavesForProfileTransition();
            app.ProfileService = new ProfileService(app.SettingsService);
            using var wallpapers = app.WallpaperService = new WallpaperService(app.MonitorService, app.SettingsService,
                new WallpaperProviderFactory(), app.LibraryService);
            using var playback = app.PlaybackService = new PlaybackService(wallpapers, app.MonitorService, app.SettingsService);
            using var playlist = app.PlaylistService = new PlaylistService(wallpapers, app.LibraryService,
                app.MonitorService, app.SettingsService, playback);
            Task.Run(() => app.LibraryService.LoadAsync()).GetAwaiter().GetResult();
            var video = app.LibraryService.Wallpapers.First(w => w.Type == WallpaperType.Video);
            var rules = app.SettingsService.Settings.Performance;
            rules.AppRules["Example.exe"] = AppPlaybackAction.Mute;
            var window = new MainWindow
            {
                ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -8000, Top = -8000, Width = 720, Height = 560
            };
            window.Show();
            PlaybackChecks.Wait(300);
            window.Left = window.Top = -8000;
            foreach (string theme in new[] { "Dark", "Light" })
            {
                ThemeService.ApplyTheme(theme);
                window.NavigateTo(typeof(PerformancePage));
                PlaybackChecks.Wait(350);
                var page = (PerformancePage)window.CurrentPage!;
                var scroll = (ScrollViewer)page.Content;
                if (page.Balanced.IsChecked != true || !page.WindowRule.Focusable ||
                    scroll.ExtentWidth > scroll.ViewportWidth + 1 || !window.NavSettings.IsVisible ||
                    window.NavSettings.TranslatePoint(new Point(0, window.NavSettings.ActualHeight), window).Y > window.ActualHeight)
                    throw new InvalidOperationException("Compact performance view or navigation failed.");
                Capture(window, theme + "-compact");
                if (page.DisplayRows.Children.OfType<Expander>().FirstOrDefault() is { } expand)
                {
                    expand.IsExpanded = true;
                    scroll.ScrollToVerticalOffset(190);
                    Capture(window, theme + "-displays");
                    var row = (DockPanel)((StackPanel)expand.Content).Children[0];
                    var rule = row.Children.OfType<ComboBox>().Single();
                    rule.SelectedIndex = 1;
                    string id = app.MonitorService.Monitors[0].DeviceId;
                    if (app.SettingsService.Settings.MonitorAssignments[id].PauseRule != PauseRule.Never)
                        throw new InvalidOperationException("Display override failed.");
                    rule.SelectedIndex = 0;
                    expand.IsExpanded = false;
                }
                page.Efficiency.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                if (rules.Preset != PerformancePreset.MaximumEfficiency) throw new InvalidOperationException("Efficiency failed.");
                page.Quality.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                if (rules.PauseOnBattery || rules.PauseRule != PauseRule.OnFullscreen) throw new InvalidOperationException("Quality failed.");
                page.WindowRule.SelectedIndex = (int)PauseRule.OnCompletelyCovered;
                if (rules.Preset != PerformancePreset.Custom) throw new InvalidOperationException("Custom rule failed.");
                page.Balanced.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                if (rules.AppRules.Count != 1 || rules.Preset != PerformancePreset.Balanced)
                    throw new InvalidOperationException("Preset changed app exceptions.");
                scroll.ScrollToEnd();
                Capture(window, theme + "-advanced");
                window.NavigateTo(typeof(ProfilesPage));
                Capture(window, theme + "-profiles");
                window.NavigateTo(typeof(SettingsPage));
                Capture(window, theme + "-settings");
                PlaybackChecks.Wait(350);
                var general = (SettingsPage)window.CurrentPage!;
                ((ScrollViewer)general.Content).ScrollToEnd();
                Capture(window, theme + "-about");
                window.NavigateTo(typeof(EffectsPage));
                PlaybackChecks.Wait(350);
                var effects = (EffectsPage)window.CurrentPage!;
                if (effects.AutoMuteToggle.IsVisible) throw new InvalidOperationException("Inactive audio controls visible.");
                effects.AudioEnabledToggle.IsChecked = true;
                PlaybackChecks.Wait(100);
                effects.VolumeSlider.Value = 45;
                if (!effects.VolumeLabel.Text.Contains("45%")) throw new InvalidOperationException("Missing default volume.");
                effects.AutoMuteToggle.BringIntoView();
                Capture(window, theme + "-audio");
                using var tray = new TrayMenu(app);
                tray.Populate();
                tray.Items["Audio"]!.PerformClick();
                if (effects.AudioEnabledToggle.IsChecked != false)
                    throw new InvalidOperationException("Tray mute did not update Effects.");
                window.NavigateTo(typeof(DisplaysPage));
                PlaybackChecks.Wait(400);
                var displays = (DisplaysPage)window.CurrentPage!;
                tray.Populate();
                tray.Items["Audio"]!.PerformClick();
                if (displays.DisplayAudio.IsChecked != true)
                    throw new InvalidOperationException("Tray unmute did not update Displays.");

                // Exercise the display template without attaching a wallpaper to Explorer.
                displays.DisplayAudio.Visibility = displays.AudioHint.Visibility = Visibility.Visible;
                displays.DisplaysList.ItemsSource = new[] {
                    new DisplayViewModel { DeviceId = "example", DisplayName = "Office", ActiveWallpaperString = "Example video",
                        SpecsString = "1920 × 1080", HasAudioControls = true, Volume = 50, ShowScaling = true },
                    new DisplayViewModel { DeviceId = "other", DisplayName = "Studio", ActiveWallpaperString = "Second video",
                        SpecsString = "1920 × 1080", HasAudioControls = true, Volume = 23, IsMuted = true, CustomVolume = true }
                };
                PlaybackChecks.Wait(150);
                DependencyObject? parent = displays.DisplayAudio;
                while (parent != null && parent is not ScrollViewer)
                    parent = VisualTreeHelper.GetParent(parent);
                var displayScroll = (ScrollViewer)parent!;
                displayScroll.ScrollToVerticalOffset(displayScroll.VerticalOffset +
                    displays.DisplayAudio.TranslatePoint(new Point(), displayScroll).Y - 8);
                PlaybackChecks.Wait(120);
                var presenter = (ContentPresenter)displays.DisplaysList.ItemContainerGenerator.ContainerFromIndex(0);
                var slider = (Slider)presenter.ContentTemplate.FindName("VolumeControl", presenter);
                var restore = (ButtonBase)presenter.ContentTemplate.FindName("RestoreVolume", presenter);
                if (restore.IsEnabled) throw new InvalidOperationException("Display created an unexpected volume override.");
                slider.Value = 37;
                Capture(window, theme + "-display-audio");
                if (!restore.IsEnabled || wallpapers.GetMonitorVolume("example") != 37)
                    throw new InvalidOperationException("Display slider did not set an independent volume.");
                restore.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                if (app.SettingsService.Settings.MonitorAssignments["example"].Volume != null)
                    throw new InvalidOperationException("Use default did not clear the override.");
                tray.Populate();
                tray.Items["Audio"]!.PerformClick();
                var dialog = new OptimizeDialog(video, new VideoSize(3840, 2160, 60, 1), true)
                {
                    Owner = window, WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -8000, Top = -8000, ShowActivated = false
                };
                dialog.Show();
                Capture(dialog, theme + "-optimize");
                dialog.Close();
                window.Width = 1120;
                window.Height = 760;
                window.NavigateTo(typeof(PerformancePage));
                PlaybackChecks.Wait(220);
                Capture(window, theme + "-wide");
                window.Width = 720;
                window.Height = 560;
            }
            window.NavigateTo(typeof(LibraryPage));
            PlaybackChecks.Wait(350);
            var library = (LibraryPage)window.CurrentPage!;
            static IEnumerable<Wpf.Ui.Controls.CardAction> WallpaperCards(DependencyObject parent)
            {
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
                {
                    var child = VisualTreeHelper.GetChild(parent, i);
                    if (child is Wpf.Ui.Controls.CardAction card) yield return card;
                    else foreach (var nested in WallpaperCards(child)) yield return nested;
                }
            }
            var cards = WallpaperCards(library.WallpaperGrid).ToArray();
            foreach (var item in app.LibraryService.Wallpapers)
            {
                var card = cards.Single(c => ReferenceEquals(c.Tag, item));
                var menu = card.ContextMenu;
                menu.PlacementTarget = card;
                PlaybackChecks.Wait(50);
                var action = menu.Items.OfType<MenuItem>().Single(i => i.Header as string == "Optimize video");
                if ((action.Visibility == Visibility.Visible) != (item.Type == WallpaperType.Video))
                    throw new InvalidOperationException("Optimize must only appear on video cards.");
            }
            window.Hide();
            app.MonitorService.Dispose();
            Console.WriteLine("Checked Performance, About, audio and video dialogs in both themes.");
            _ = AudioPeakMeter.AudibleAppId();
            var work = Task.Run(async () =>
            {
                if (new VideoSize(2160, 3840, 60, 1).Limit(1080) != new VideoSize(1080, 1920, 30, 1) ||
                    new VideoSize(1280, 720, 24000, 1001).Limit(1080) != new VideoSize(1280, 720, 24000, 1001))
                    throw new InvalidOperationException("Portrait or frame-rate limit failed.");
                var hash = SHA256.HashData(File.ReadAllBytes(video.EffectivePath));
                var original = await VideoOptimizer.InspectAsync(video.EffectivePath);
                var target = original.Limit(720);
                var progress = new Progress<double>();
                Console.WriteLine($"Encoding {original} to {target}.");
                try
                {
                    await app.LibraryService.OptimizeAsync(video, target, progress, new CancellationToken(true));
                    throw new InvalidOperationException("Canceled conversion unexpectedly completed.");
                }
                catch (OperationCanceledException) { }
                var copy = await app.LibraryService.OptimizeAsync(video, target, progress, default);
                if (!app.LibraryService.IsOptimizedCopy(copy) || !File.Exists(copy.EffectivePath) ||
                    await VideoOptimizer.InspectAsync(copy.EffectivePath) != target)
                    throw new InvalidOperationException("Invalid optimized copy.");
                await app.LibraryService.RemoveWallpaperAsync(copy.Id);
                if (File.Exists(copy.EffectivePath) || !hash.SequenceEqual(SHA256.HashData(File.ReadAllBytes(video.EffectivePath))))
                    throw new InvalidOperationException("Copy removal or original integrity failed.");
                Console.WriteLine("Verified encoded video, copy cleanup and original SHA-256.");
            });
            while (!work.IsCompleted) PlaybackChecks.Wait(50);
            work.GetAwaiter().GetResult();
        }
        finally { folder.Delete(true); }
    }
}
