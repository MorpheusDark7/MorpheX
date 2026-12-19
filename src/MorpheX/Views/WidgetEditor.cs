using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using MorpheX.Core.Configuration;
using MorpheX.Services;
using MorpheX.Widgets;
using Button = System.Windows.Controls.Button;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using K = MorpheX.Core.Configuration.WidgetKind;

namespace MorpheX;

public partial class WidgetsPage
{
    private WidgetFrame? Frame => Host.WidgetService.Find(_kind, Selected);
    private bool _building;
    private readonly List<Button> _styleButtons = [];

    internal void OpenEditor(WidgetKind kind, WidgetCopy? copy = null)
    {
        CloseFontChooser();
        bool same = Editor.IsVisible && _kind == kind && _copy == copy;
        double offset = same ? Scroll.VerticalOffset : 0;
        _building = true;
        _sections.Clear();
        if (!same) { QuickOffset.Y = 0; EditorSections.Clip = null; }
        EditButton.Visibility = Visibility.Collapsed;
        UpdateBadges();
        _kind = kind;
        _copy = copy;
        PageHeading.Text = NameOf(kind);
        Gallery.Visibility = ProfilesButton.Visibility = Visibility.Collapsed;
        Editor.Visibility = BackButton.Visibility = Visibility.Visible;
        DeleteButton.Visibility = copy == null ? Visibility.Collapsed : Visibility.Visible;
        Backdrop.Background = BackgroundFor("violet-hour");
        WeatherLocationInput.Clear();
        PopulateControlsFromSettings(Selected);
        ClockStyles.Visibility = kind == K.Clock ? Visibility.Visible : Visibility.Collapsed;
        Typography.Visibility = kind is K.Clock or K.Day or K.Quote ? Visibility.Visible : Visibility.Collapsed;
        if (kind == K.Clock && _styleButtons.Count == 0) BuildStyleChoices();
        if (Typography.Visibility == Visibility.Visible)
        {
            FontCategory.ItemsSource = new[] { "All fonts", "Favorites", "Futuristic", "Retro", "Elegant", "Essentials", "Windows", "Imported" };
            FontCategory.SelectedIndex = 0;
            FontSearch.Clear();
            ReloadFonts();
        }
        Advanced.Children.Clear();
        ToolOptions.Children.Clear();
        Placement.Children.Clear();
        if (kind == K.Clock) ClockHeader.Content = SectionHeader("Clock style", StyleChoices);
        if (kind == K.Weather) WeatherHeader.Content = SectionHeader("Location", WeatherFields);
        if (Typography.Visibility == Visibility.Visible) TypeHeader.Content = SectionHeader("Typeface", TypeFields);
        BuildControls();
        RenderPreview();
        Scroll.ScrollToVerticalOffset(offset);
        _building = false;
        if (!same) Reveal(Editor);
    }

    private void RefreshSelection()
    {
        Frame?.Refresh();
        RenderPreview();
    }

    private void RenderPreview()
    {
        UpdateBadges();
        SyncQuickControls();
        if (_kind == K.Clock)
        {
            for (int i = 0; i < _styleButtons.Count; i++)
            {
                var button = _styleButtons[i];
                button.SetResourceReference(Button.BorderBrushProperty, i == (int)Design.Layout ? "MxAccentBrush" : "CardStrokeColorDefaultBrush");
                button.BorderThickness = new Thickness(i == (int)Design.Layout ? 2 : 1);
            }
        }
        if (Frame is { } frame && _kind is not (K.Clock or K.Day))
        {
            _sample = null;
            Preview.Content = new Border
            {
                Background = new VisualBrush((Visual)frame.Window.Content) { Stretch = Stretch.Uniform },
                Width = Math.Max(180, frame.Window.ActualWidth),
                Height = Math.Max(100, frame.Window.ActualHeight),
                Opacity = frame.Window.Opacity
            };
        }
        else
        {
            if (_sample == null || !_sample.Matches(_kind, Selected))
                _sample = new WidgetPreview(_kind, Selected, _kind == K.Photos
                    ? (BackgroundFor("sea-glass") as ImageBrush)?.ImageSource : null);
            Preview.Content = _sample.Render();
        }
        if (Typography.Visibility == Visibility.Visible)
        {
            int id = _kind == K.Day ? Selected.DayFontMode : _kind == K.Quote ? Selected.QuoteFontMode : Selected.ClockFontMode;
            string key = Design.Font.Length > 0 ? Design.Font : "preset:" + id;
            var selected = _fonts.Find(f => f.Key == key);
            var fallback = _fonts.Find(f => f.Key == "preset:" + id) ?? _fonts[0];
            FontSample.FontFamily = (selected ?? fallback).Family;
            FontSample.Text = _kind == K.Clock ? "08:24" : "WEDNESDAY";
            FontSample.Tag = (selected ?? fallback).Key;
            FontStatus.Text = selected != null ? selected.Name + (selected.UppercaseOnly ? " · Uppercase only" : "")
                : $"Font unavailable for text. Using {fallback.Name}.";
        }
        RefreshSummaries();
    }

    private WidgetPreview? _sample;

    private void ClearPreview()
    {
        Preview.Content = null;
        _sample = null;
    }

    private static void Preset(WidgetSettings settings, ClockLayout layout)
    {
        var d = settings.Design(K.Clock);
        d.Layout = layout;
        d.Font = d.MinuteFont = d.DateFont = "";
        d.Vertical = false;
        d.Separator = layout == ClockLayout.Minimal ? "  " : ":";
        d.Weight = layout is ClockLayout.Stacked or ClockLayout.Flip ? 650 : 400;
        d.DateFormat = layout switch
        {
            ClockLayout.Stacked => "dd ddd MMM",
            ClockLayout.Horizon => "dddd",
            ClockLayout.Editorial => "dddd, d MMMM",
            _ => "ddd, MMM d"
        };
        d.Tracking = null;
        settings.ClockTextAlignment = 1;
        settings.ClockFontMode = layout switch
        {
            ClockLayout.Stacked => 8,
            ClockLayout.Editorial => 11,
            ClockLayout.Horizon => 18,
            ClockLayout.Flip => 14,
            ClockLayout.Ring => 20,
            ClockLayout.Digital => 21,
            ClockLayout.Minimal => 27,
            _ => 0
        };
    }

    private void BuildStyleChoices()
    {
        foreach (var layout in Enum.GetValues<ClockLayout>())
        {
            var example = new WidgetSettings();
            Preset(example, layout);
            var face = new ClockFace();
            face.Configure(example, 34, Brushes.White, Brushes.WhiteSmoke, DateTime.Today.AddHours(8).AddMinutes(24));
            var column = new StackPanel();
            column.Children.Add(new Viewbox { Height = 65, Margin = new Thickness(4), Child = face, StretchDirection = StretchDirection.DownOnly });
            column.Children.Add(Sample(layout.ToString(), 12));
            var button = new Button
            {
                Content = column,
                Margin = new Thickness(0, 0, 8, 8),
                Padding = new Thickness(3, 3, 3, 7),
                Background = new SolidColorBrush(Color.FromRgb(33, 38, 46)),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            button.Click += (_, _) =>
            {
                Preset(Selected, layout);
                OpenEditor(K.Clock, _copy);
                RefreshSelection();
                QueueSave();
            };
            System.Windows.Automation.AutomationProperties.SetName(button, layout.ToString());
            StyleChoices.Children.Add(button);
            _styleButtons.Add(button);
        }
    }

    private void Visibility_Click(object sender, RoutedEventArgs e)
    {
        Selected.Enable(_kind, !Selected.Enabled(_kind));
        Host.WidgetService.ApplySettings();
        PopulateControlsFromSettings(Selected);
        RenderPreview();
        QueueSave();
    }

    private void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        var options = Selected.Snapshot(false);
        foreach (var k in Enum.GetValues<K>())
            if (k != _kind && options.Enabled(k)) options.Enable(k, false);
        // Avoid duplicating unrelated private content into other widget snapshots.
        if (_kind != K.Notes) options.NotesText = "";
        if (_kind != K.Day) options.DayCustomText = "";
        if (_kind != K.Weather)
        {
            options.WeatherLocationName = "";
            options.WeatherLat = options.WeatherLon = 0;
        }
        options.Designs = new() { [_kind] = Design.Copy() };
        options.Design(_kind).Locked = options.Design(_kind).PassThrough = false;
        options.Design(_kind).Group = "";
        options.FavoriteFonts.Clear();
        var (x, y) = options.Position(_kind);
        options.Move(_kind, x + 48, y + 48);
        options.Enable(_kind, Selected.Enabled(_kind));
        var copy = new WidgetCopy(_kind, options);
        Root.Copies.Add(copy);
        Host.WidgetService.ApplySettings();
        OpenEditor(_kind, copy);
        QueueSave();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_copy == null || !Views.ModernDialogWindow.Confirm("Widgets", "Delete this copy?",
            "This removes its content and settings from the active profile.", "Delete", "Cancel", owner: Window.GetWindow(this))) return;
        Root.Copies.Remove(_copy);
        Host.WidgetService.ApplySettings();
        ShowGallery();
        QueueSave();
    }

    private sealed record Row(string Key, string Name, FontFamily Family, bool Favorite, string Preview);
    private List<FontChoice> _fonts = [];

    private void ReloadFonts()
    {
        _fonts = WidgetFonts.Browse(_kind).ToList();
        FilterFonts(this, new RoutedEventArgs());
    }

    private void FilterFonts(object sender, RoutedEventArgs e)
    {
        if (FontList == null || FontSearch == null) return;
        var previous = (FontList.SelectedItem as Row)?.Key ?? FontSample.Tag as string;
        string category = FontCategory.SelectedItem as string ?? "All fonts";
        string query = FontSearch.Text.Trim();
        FontList.ItemsSource = _fonts.Where(f => (category == "All fonts" || f.Category == category ||
            category == "Favorites" && Root.FavoriteFonts.Contains(f.Key)) &&
            f.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Select(f => new Row(f.Key, f.Name, f.Family, Root.FavoriteFonts.Contains(f.Key),
                _kind == K.Clock ? "08:24" : "WEDNESDAY")).ToList();
        FontEmpty.Visibility = FontList.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        FontList.SelectedItem = FontList.Items.OfType<Row>().FirstOrDefault(row => row.Key == previous);
        FontSelectionChanged(sender, e);
    }

    private void FontSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (ApplyFont == null) return;
        ApplyFont.IsEnabled = FontList.SelectedItem is Row;
    }

    private void ChooseFont_Click(object sender, RoutedEventArgs e)
    {
        Scroll.Visibility = Visibility.Collapsed;
        FontChooser.Visibility = Visibility.Visible;
        FontSearch.Clear();
        FontCategory.SelectedIndex = 0;
        FontList.SelectedItem = FontList.Items.OfType<Row>().FirstOrDefault(row => row.Key == FontSample.Tag as string);
        if (FontList.SelectedItem != null) FontList.ScrollIntoView(FontList.SelectedItem);
        FontSearch.Focus();
    }

    private void CloseFontChooser()
    {
        FontChooser.Visibility = Visibility.Collapsed;
        Scroll.Visibility = Visibility.Visible;
    }

    private void CancelFont_Click(object sender, RoutedEventArgs e)
    {
        CloseFontChooser();
        ChooseFont.Focus();
    }

    private void FontChooser_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape) CancelFont_Click(sender, e);
        else if (e.Key == System.Windows.Input.Key.Enter && (FontList.IsKeyboardFocusWithin || FontSearch.IsKeyboardFocusWithin)
                 && e.OriginalSource is not ToggleButton)
        {
            if (FontList.SelectedItem == null && FontList.Items.Count > 0) FontList.SelectedIndex = 0;
            PickFont(sender, e);
        }
        else return;
        e.Handled = true;
    }

    private void Star_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: Row row }) return;
        if (!Root.FavoriteFonts.Remove(row.Key)) Root.FavoriteFonts.Add(row.Key);
        FilterFonts(sender, e);
        QueueSave();
    }

    private void PickFont(object sender, RoutedEventArgs e)
    {
        if (_building || FontList.SelectedItem is not Row row) return;
        if (row.Key.StartsWith("preset:") && int.TryParse(row.Key[7..], out int id))
        {
            Design.Font = "";
            if (_kind == K.Clock) Selected.ClockFontMode = id;
            else if (_kind == K.Day) Selected.DayFontMode = id;
            else Selected.QuoteFontMode = id;
        }
        else Design.Font = row.Key;
        CancelFont_Click(sender, e);
        PopulateControlsFromSettings(Selected);
        RefreshSelection();
        QueueSave();
    }

    private void ImportFont_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "Font files|*.ttf;*.otf", Title = "Choose a trusted font for local use" };
        if (dialog.ShowDialog() != true) return;
        ImportFont(dialog.FileName);
    }

    internal void ImportFont(string path)
    {
        FontChoice choice;
        try
        {
            choice = WidgetFonts.Import(path);
        }
        catch (Exception ex)
        {
            FontStatus.Text = ex is System.IO.InvalidDataException ? ex.Message
                : "Could not open this font. Choose a readable TTF or OTF file.";
            return;
        }
        if (_kind == K.Clock && !choice.SupportsTime)
        {
            FontStatus.Text = $"{choice.Name} imported for Weekday and Quote. Clock needs digits and a colon.";
            return;
        }
        Design.Font = choice.Key;
        double offset = Scroll.VerticalOffset;
        OpenEditor(_kind, _copy);
        FontCategory.SelectedItem = "Imported";
        FontList.SelectedItem = FontList.Items.OfType<Row>().FirstOrDefault(row => row.Key == choice.Key);
        RefreshSelection();
        QueueSave();
        Scroll.ScrollToVerticalOffset(offset);
    }
}
