using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using MorpheX.Core.Configuration;
using MorpheX.Services;
using Application = System.Windows.Application;

namespace MorpheX.Widgets;

public partial class NotesWidget : Window
{
    private readonly WidgetSettings _settings;
    private bool _loading = true;

    public NotesWidget(WidgetSettings settings, bool preview = false)
    {
        InitializeComponent();
        _settings = settings;
        if (preview) return;

        Left   = settings.NotesX;
        Top    = settings.NotesY;
        Width  = Math.Max(140, settings.NotesWidth);
        Height = Math.Max(100, settings.NotesHeight);

        ApplyTheme();

        Loaded  += OnLoaded;
        Closing += OnClosing;
        SizeChanged += OnSizeChanged;
    }

    public void RefreshDisplay() => ApplyTheme();

    public void ApplyTheme()
    {
        Background = System.Windows.Media.Brushes.Transparent;
        bool isLight = WidgetStyles.LightCard(_settings, WidgetKind.Notes);
        WidgetStyles.ApplyCard(CardBorder, _settings, WidgetKind.Notes);

        NoteText.FontSize = _settings.NotesFontSize switch { 0 => 11, 2 => 16, 3 => 18, _ => 13 };

        var (textBrush, headerBrush) = _settings.NotesColorMode switch
        {
            1 => (new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 56, 189, 248))),
            2 => (new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(74, 222, 128)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 74, 222, 128))),
            3 => (new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(192, 132, 252)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 192, 132, 252))),
            4 => (new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 146, 60)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(160, 251, 146, 60))),
            5 => (new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(254, 240, 138)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(180, 254, 240, 138))),
            _ => (WidgetStyles.GetWidgetForeground(isLight), WidgetStyles.GetWidgetSubtleForeground(isLight))
        };

        if (isLight && _settings.NotesShowBackground && _settings.NotesColorMode != 0)
        {
            textBrush = WidgetStyles.OnLightCard(textBrush);
            headerBrush = WidgetStyles.GetWidgetSubtleForeground(true);
        }
        HeaderTitleText.Foreground = headerBrush;
        var design = _settings.Design(WidgetKind.Notes);
        HeaderPanel.Visibility = design.StyleIndex == 1 ? Visibility.Collapsed : Visibility.Visible;
        NoteText.FontFamily = new System.Windows.Media.FontFamily(design.StyleIndex switch
        {
            1 => "Segoe UI", 2 => "Cascadia Mono, Consolas", 3 => "Segoe Print", _ => "Segoe UI"
        });
        NoteText.Foreground = WidgetStyles.ParseColor(design.Ink, out var ink) ? new System.Windows.Media.SolidColorBrush(ink) : textBrush;
        NoteText.CaretBrush = textBrush;

        Opacity = Math.Clamp(_settings.NotesOpacity > 0 ? _settings.NotesOpacity : 1.0, 0.2, 1.0);

        if (ToggleCardMenu != null)
            ToggleCardMenu.Header = _settings.NotesShowBackground ? "Hide background" : "Show background";
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        NoteText.Text = _settings.NotesText;
        _loading = false;
    }

    private void NoteText_Changed(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (_loading) return;
        _settings.NotesText = NoteText.Text;
        DebouncedSave();
    }

    public void Reposition()
    {
        Left = _settings.NotesX;
        Top = _settings.NotesY;
        if (_settings.NotesWidth > 50) Width = _settings.NotesWidth;
        if (_settings.NotesHeight > 50) Height = _settings.NotesHeight;
        NoteText.Text = _settings.NotesText ?? string.Empty;
        ApplyTheme();
    }

    private void ToggleCard_Click(object sender, RoutedEventArgs e)
    {
        _settings.NotesShowBackground = !_settings.NotesShowBackground;
        ApplyTheme();
        Save();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _settings.NotesWidth  = ActualWidth;
        _settings.NotesHeight = ActualHeight;
        DebouncedSave();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _settings.NotesX      = Left;
        _settings.NotesY      = Top;
        _settings.NotesWidth  = ActualWidth;
        _settings.NotesHeight = ActualHeight;
        _settings.NotesText   = NoteText.Text;
        Save();
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        _settings.NotesX = Left;
        _settings.NotesY = Top;
        WidgetWindowHelper.ScheduleWidgetPositionSave(this);
    }

    private void DebouncedSave() => WidgetWindowHelper.ScheduleWidgetPositionSave(this);

    private void Save()
    {
        var app = (App)Application.Current;
        _ = app.SettingsService.SaveAsync();
    }
}
