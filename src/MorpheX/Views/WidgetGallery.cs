using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MorpheX.Core.Configuration;
using MorpheX.Services;
using MorpheX.Widgets;
using MorpheX.Views;
using Application = System.Windows.Application;
using Button = System.Windows.Controls.Button;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using Orientation = System.Windows.Controls.Orientation;
using Panel = System.Windows.Controls.Panel;
using K = MorpheX.Core.Configuration.WidgetKind;

namespace MorpheX;

public partial class WidgetsPage
{
    private static App Host => (App)Application.Current;
    private static WidgetSettings Root => Host.SettingsService.Settings.Widgets;
    private WidgetCopy? _copy;
    private WidgetKind _kind;
    private string? _profile;
    private WidgetSettings Selected => _copy?.Options ?? Root;
    private WidgetDesign Design => Selected.Design(_kind);
    private readonly DispatcherTimer _save = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly Dictionary<string, ImageBrush> _images = [];
    private readonly List<(TextBlock Badge, WidgetKind Kind, WidgetSettings Options, Button Tile)> _badges = [];

    private void SetupGallery()
    {
        _save.Tick += (_, _) => FlushSave();
        SizeChanged += (_, _) =>
        {
            foreach (var grid in new[] { TimeGallery, DesktopGallery, CopiesGallery, ToolsGallery })
                grid.Columns = ActualWidth < 780 ? 2 : 3;
            StyleChoices.Columns = ActualWidth < 780 ? 2 : 4;
        };
    }

    private void QueueSave()
    {
        _save.Stop();
        _save.Start();
    }

    private void FlushSave()
    {
        if (!_save.IsEnabled) return;
        _save.Stop();
        _ = Host.SettingsService.SaveAsync();
    }

    private static string NameOf(K kind) => kind switch
    {
        K.Day => "Weekday",
        K.Media => "Media player",
        K.Focus => "Focus timer",
        K.Tasks => "To-do list",
        K.Photos => "Slideshow",
        K.SystemMonitor => "System monitor",
        K.Launcher => "App launcher",
        K.Network => "Network speed",
        _ => kind.ToString()
    };

    private static void Reveal(UIElement element)
    {
        if (!SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast) return;
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(.55, 1, TimeSpan.FromMilliseconds(145))
        { FillBehavior = FillBehavior.Stop, EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
    }

    private void ShowGallery()
    {
        CloseFontChooser();
        ClearPreview();
        _copy = null;
        if (_profile != Host.ProfileService.ActiveProfileId) FilterAll.IsChecked = true;
        _profile = Host.ProfileService.ActiveProfileId;
        PageHeading.Text = "Widgets";
        Editor.Visibility = BackButton.Visibility = Visibility.Collapsed;
        EditButton.Visibility = Visibility.Visible;
        QuickOffset.Y = 0;
        Gallery.Visibility = ProfilesButton.Visibility = Visibility.Visible;
        EditButton.Content = Host.WidgetService.Editing ? "Done" : "Edit desktop";
        EditingBar.Visibility = Host.WidgetService.Editing ? Visibility.Visible : Visibility.Collapsed;
        PopulateControlsFromSettings(Root);
        _badges.Clear();
        foreach (var grid in new[] { TimeGallery, DesktopGallery, ToolsGallery, CopiesGallery }) grid.Children.Clear();
        foreach (var kind in new[] { K.Clock, K.Day, K.Calendar }) Tile(TimeGallery, kind);
        foreach (var kind in new[] { K.Media, K.Weather, K.Notes, K.Quote, K.SystemMonitor, K.Photos }) Tile(DesktopGallery, kind);
        foreach (var kind in new[] { K.Focus, K.Countdown, K.Tasks, K.Launcher, K.Battery, K.Network }) Tile(ToolsGallery, kind);
        foreach (var copy in Root.Copies) Tile(CopiesGallery, copy.Kind, copy);
        CopiesPanel.Visibility = Root.Copies.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateBadges();
        Scroll.ScrollToTop();
        Reveal(Gallery);
    }

    private void Filter_Checked(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && _badges.Count > 0) UpdateBadges();
    }

    private async void ClearAll_Click(object sender, RoutedEventArgs e)
    {
        var id = _profile;
        var profile = Host.ProfileService.Profiles.FirstOrDefault(p => p.Id == id);
        if (profile == null || !ModernDialogWindow.Confirm("Widgets", "Clear all widgets?",
            $"Turn off every widget and copy in “{profile.Name}”? Your notes, positions and styles will be kept.",
            "Clear all", "Cancel", ModernDialogIcon.Warning) || id != Host.ProfileService.ActiveProfileId) return;

        _save.Stop();
        Host.WidgetService.ClearAll();
        FilterAll.IsChecked = true;
        UpdateBadges();
        await Host.SettingsService.SaveAsync();
    }

    private void UpdateBadges()
    {
        int count = Enum.GetValues<K>().Count(Root.Enabled) + Root.Copies.Count(c => c.Options.Enabled(c.Kind));
        FilterAll.Content = $"All  {_badges.Count}";
        FilterOn.Content = $"On desktop  {count}";
        FilterOff.Content = $"Off  {_badges.Count - count}";
        ClearWidgets.IsEnabled = count > 0;
        int visible = 0;
        foreach (var (badge, kind, options, tile) in _badges)
        {
            bool enabled = options.Enabled(kind);
            bool show = FilterAll.IsChecked == true || (FilterOn.IsChecked == true) == enabled;
            tile.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) visible++;
            var design = options.Designs.GetValueOrDefault(kind);
            bool locked = Root.WidgetsLocked || design?.Locked == true;
            bool through = design?.PassThrough == true;
            badge.Text = enabled ? "On" : "Off";
            var flags = (StackPanel)badge.Parent;
            flags.Children[0].Visibility = locked ? Visibility.Visible : Visibility.Collapsed;
            flags.Children[1].Visibility = through ? Visibility.Visible : Visibility.Collapsed;
            System.Windows.Automation.AutomationProperties.SetItemStatus(tile, badge.Text +
                (locked ? ", position locked" : "") + (through ? ", click through" : ""));
            badge.SetResourceReference(TextBlock.ForegroundProperty,
                enabled ? "AccentTextFillColorPrimaryBrush" : "MxSecondaryBrush");
        }
        static Visibility Group(Panel panel) => panel.Children.Cast<UIElement>().Any(t => t.Visibility == Visibility.Visible)
            ? Visibility.Visible : Visibility.Collapsed;
        TimeHeading.Visibility = TimeGallery.Visibility = Group(TimeGallery);
        DesktopHeading.Visibility = DesktopGallery.Visibility = Group(DesktopGallery);
        ToolsHeading.Visibility = ToolsGallery.Visibility = Group(ToolsGallery);
        CopiesPanel.Visibility = Group(CopiesGallery);
        NoMatches.Visibility = visible == 0 ? Visibility.Visible : Visibility.Collapsed;
        NoMatches.Text = count == 0 ? "No widgets on this desktop. Choose All to add one." : "All widgets are on your desktop.";
        string title = Host.ProfileService.Profiles.FirstOrDefault(p => p.Id == _profile)?.Name ?? "Desktop";
        ProfileLabel.Text = title;
        ProfileLabel.MaxWidth = Math.Max(155, ActualWidth - 365);
        ProfileLabel.TextTrimming = TextTrimming.CharacterEllipsis;
    }

    private Brush BackgroundFor(string sample)
    {
        if (_images.TryGetValue(sample, out var cached)) return cached;
        string path = Path.Combine(AppContext.BaseDirectory, "Assets", "DefaultWallpapers", sample + ".jpg");
        if (!File.Exists(path)) return Brushes.MidnightBlue;
        var source = new BitmapImage();
        source.BeginInit();
        source.UriSource = new Uri(path);
        source.DecodePixelWidth = 800;
        source.CacheOption = BitmapCacheOption.OnLoad;
        source.EndInit();
        var brush = new ImageBrush(source) { Stretch = Stretch.UniformToFill };
        brush.Freeze();
        return _images[sample] = brush;
    }

    private static TextBlock Sample(string text, double size, string font = "Segoe UI Semibold") => new()
    {
        Text = text,
        FontSize = size,
        TextAlignment = TextAlignment.Center,
        FontFamily = new FontFamily(font),
        Foreground = Brushes.White
    };

    private FrameworkElement SampleFor(K kind)
    {
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        void Line(string text, double size, string face = "Segoe UI Semibold") => stack.Children.Add(Sample(text, size, face));
        switch (kind)
        {
            case K.Clock: Line("08:24", 52, "Segoe UI Light"); Line("Friday, December 18", 12); break;
            case K.Day:
                var day = Sample("W E D N E S D A Y", 25);
                day.FontFamily = WidgetFonts.Resolve(WidgetFonts.Day, 18);
                stack.Children.Add(day);
                break;
            case K.Calendar: Line("December", 16); Line("M    T    W    T    F    S    S", 13); Line("14   15   16   17   18   19   20", 13); break;
            case K.Media:
                var bars = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                foreach (int height in new[] { 8, 14, 26, 18, 32, 40, 16, 9, 25, 46, 34, 21, 16, 24, 10, 22, 32, 14, 8 })
                    bars.Children.Add(new Border { Background = Brushes.White, Height = height, Width = 4, Margin = new Thickness(2), CornerRadius = new CornerRadius(2) });
                stack.Children.Add(bars);
                Line("◀     Ⅱ     ▶", 14); break;
            case K.Weather: Line("☀   24°", 36); Line("Clear skies    27° / 19°", 13); break;
            case K.Notes: Line("Weekend plans", 19); Line("Walk by the lake at sunrise", 14, "Segoe UI"); break;
            case K.Quote: Line("“ Leave a little room", 19, "Georgia"); Line("for the unexpected. ”", 19, "Georgia"); break;
            case K.SystemMonitor: Line("18%      42%      7%", 21); Line("CPU          RAM         GPU", 12); break;
            case K.Focus: Line("25:00", 38); Line("Focus", 14); break;
            case K.Countdown: Line("Summer break", 15); Line("14d  06:42:10", 25); break;
            case K.Tasks: Line("☑   Plan the week", 16); Line("☐   Finish the mix", 16); break;
            case K.Launcher: Line("Paint     Calculator", 18); break;
            case K.Battery: Line("86%", 36); Line("On battery", 13); break;
            case K.Network: Line("↓ 340    ↑ 58", 25); Line("KB/s", 14); break;
        }
        return stack;
    }

    private void Tile(Panel parent, K kind, WidgetCopy? copy = null)
    {
        var button = new Wpf.Ui.Controls.Button
        {
            Margin = new Thickness(0, 0, 10, 10),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            ToolTip = "Customize " + NameOf(kind)
        };
        var box = new StackPanel();
        string? sample = kind switch
        {
            K.Clock => "violet-hour",
            K.Day => "sea-glass",
            K.Calendar => "emerald-peaks",
            K.Photos => "fluid-ribbon",
            _ => null
        };
        var visual = new Border
        {
            Height = 124,
            CornerRadius = new CornerRadius(5, 5, 0, 0),
            Background = sample == null ? new SolidColorBrush(Color.FromRgb(33, 38, 46)) : BackgroundFor(sample),
            Child = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(sample == null || kind == K.Photos ? (byte)0 : (byte)80, 0, 0, 0)),
                Padding = new Thickness(15),
                Child = new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = SampleFor(kind) }
            }
        };
        box.Children.Add(visual);
        var row = new DockPanel { Margin = new Thickness(13, 10, 13, 11) };
        var badge = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        var flags = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(flags, Dock.Right);
        flags.Children.Add(new Wpf.Ui.Controls.SymbolIcon { Symbol = Wpf.Ui.Controls.SymbolRegular.LockClosed24,
            FontSize = 14, ToolTip = "Position locked", Margin = new Thickness(4, 0, 4, 0) });
        flags.Children.Add(new Wpf.Ui.Controls.SymbolIcon { Symbol = Wpf.Ui.Controls.SymbolRegular.CursorClick24,
            FontSize = 14, ToolTip = "Click through", Margin = new Thickness(4, 0, 4, 0) });
        flags.Children.Add(badge);
        row.Children.Add(flags);
        _badges.Add((badge, kind, copy?.Options ?? Root, button));
        string label = NameOf(kind);
        if (copy != null) label += " " + (Root.Copies.TakeWhile(c => c != copy).Count(c => c.Kind == kind) + 2);
        row.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        box.Children.Add(row);
        button.Content = box;
        button.Click += (_, _) => OpenEditor(kind, copy);
        System.Windows.Automation.AutomationProperties.SetName(button, "Customize " + label);
        parent.Children.Add(button);
    }

    private void Back_Click(object sender, RoutedEventArgs e) => ShowGallery();

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        var service = Host.WidgetService;
        service.SetEditing(!service.Editing);
    }

    internal void UpdateEditingState()
    {
        var service = Host.WidgetService;
        EditingBar.Visibility = service.Editing ? Visibility.Visible : Visibility.Collapsed;
        EditButton.Content = service.Editing ? "Done" : "Edit desktop";
        if (Editor.Visibility == Visibility.Visible)
        {
            SyncQuickControls();
            RefreshSummaries();
        }
    }

    private void Undo_Click(object sender, RoutedEventArgs e) => Host.WidgetService.Undo(false);
    private void Redo_Click(object sender, RoutedEventArgs e) => Host.WidgetService.Undo(true);
    private void Recover_Click(object sender, RoutedEventArgs e) => Host.WidgetService.RepositionAll();
}
