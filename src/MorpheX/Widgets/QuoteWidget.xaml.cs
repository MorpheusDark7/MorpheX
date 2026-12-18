using System.Windows;
using System.Windows.Input;
using MorpheX.Core.Configuration;
using MorpheX.Services;
using Application = System.Windows.Application;

namespace MorpheX.Widgets;

public partial class QuoteWidget : Window
{
    private readonly WidgetSettings _settings;

    private static readonly string[] Quotes =
    [
        "The first sketch gives the next one something to argue with.",
        "Put the shoes by the door tonight.",
        "A slow walk can take you further into a place.",
        "Leave a sentence unfinished if it helps you start tomorrow.",
        "Your hands can learn a rhythm your head keeps getting wrong.",
        "The quickest way back into a book is to leave it open.",
        "A mistake in pencil costs a little paper.",
        "Make a small version while the idea is still warm.",
        "Give the difficult paragraph the quietest part of your day.",
        "The lake keeps moving even when the mountains in it look still.",
        "Read the page aloud. Your ear has its own red pen.",
        "Keep a little room on the desk for accidents.",
        "An hour spent sharpening the blade shows up in every cut.",
        "Teach someone the part you just figured out.",
        "Some questions need a night by the window.",
        "Put a date on the first attempt. You will want to see it again.",
        "The last ten minutes of practice count on the slow days too.",
        "Learn the names of three trees on your street.",
        "Leave the next person a clearer map.",
        "A closed notebook can have a very busy afternoon.",
        "When the view gets too familiar, sit on the other side of the table.",
        "The best part of taking a wrong turn is sometimes the bakery.",
        "You can put the heavy thing down before you decide where it goes.",
        "The first mile is allowed to be a walk.",
        "Look at the sky before you choose a color.",
        "A garden measures patience in leaves.",
        "Some days the whole job is getting the tools back in order.",
        "A kind correction can keep a beginner at the piano.",
        "Save a copy of the strange version.",
        "The light changes while you wait for the perfect photograph.",
    ];

    public QuoteWidget(WidgetSettings settings)
    {
        InitializeComponent();
        _settings = settings;
        WidgetFonts.PopulateMenu(FontMenu, WidgetFonts.Quote, FontPreset_Click);

        Left = settings.QuoteX;
        Top  = settings.QuoteY;

        ApplyTheme();
        UpdateLockState();
        _rotation.Tick += (_, _) => ShowQuote(_settings.QuoteIndex + 1);
        Closed += (_, _) => _rotation.Stop();
        RefreshDisplay();

        Closing += OnClosing;
    }

    private readonly System.Windows.Threading.DispatcherTimer _rotation = new();
    private string[] _lines = Quotes;

    public void RefreshDisplay()
    {
        ApplyTheme();
        var design = _settings.Design(WidgetKind.Quote);
        var custom = design.CustomQuotes.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        _lines = custom.Length == 0 ? Quotes : custom;
        ShowQuote(_settings.QuoteIndex);
        _rotation.Stop();
        if (design.RotationMinutes > 0)
        {
            _rotation.Interval = TimeSpan.FromMinutes(Math.Clamp(design.RotationMinutes, 1, 1440));
            _rotation.Start();
        }
    }

    public void ApplyTheme()
    {
        Background = System.Windows.Media.Brushes.Transparent;
        bool isLight = _settings.WidgetTheme == 1;
        WidgetStyles.ApplyFrostedGlass(CardBorder, _settings.QuoteShowBackground, cornerRadius: 12, isLightTheme: isLight);

        QuoteText.FontSize = _settings.QuoteFontSize switch { 0 => 11, 2 => 16, _ => 13 };
        AuthorText.FontSize = _settings.QuoteFontSize switch { 0 => 10, 2 => 13, _ => 11 };

        QuoteText.FontFamily = WidgetFonts.Resolve(WidgetFonts.Quote, _settings.QuoteFontMode);

        var (textBrush, markBrush, authorBrush) = _settings.QuoteColorMode switch
        {
            1 => (new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(100, 56, 189, 248)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(170, 56, 189, 248))),
            2 => (new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(74, 222, 128)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(100, 74, 222, 128)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(170, 74, 222, 128))),
            3 => (new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(192, 132, 252)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(100, 192, 132, 252)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(170, 192, 132, 252))),
            4 => (new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 146, 60)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(100, 251, 146, 60)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(170, 251, 146, 60))),
            5 => (new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 113, 133)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(100, 251, 113, 133)),
                  new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(170, 251, 113, 133))),
            _ => (WidgetStyles.GetWidgetForeground(isLight),
                  isLight ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0x35, 0x22, 0x1E, 0x18))
                          : new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF)),
                  WidgetStyles.GetWidgetSubtleForeground(isLight))
        };

        QuoteMarkText.Foreground = markBrush;
        var style = _settings.Design(WidgetKind.Quote);
        QuoteText.FontFamily = WidgetFonts.Face(style.Font, QuoteText.FontFamily);
        QuoteText.FontWeight = FontWeight.FromOpenTypeWeight(style.Weight is >= 100 and <= 950 ? style.Weight : 400);
        QuoteText.Foreground = WidgetFonts.Ink(style, textBrush);
        AuthorText.Foreground = authorBrush;

        Opacity = Math.Clamp(_settings.QuoteOpacity > 0 ? _settings.QuoteOpacity : 1.0, 0.2, 1.0);

        if (ToggleCardMenu != null)
            ToggleCardMenu.Header = _settings.QuoteShowBackground ? "Hide Background Card" : "Show Background Card";
    }

    private void ShowQuote(int index)
    {
        index = ((index % _lines.Length) + _lines.Length) % _lines.Length;
        _settings.QuoteIndex = index;
        QuoteText.Text  = _lines[index];
        AuthorText.Text = _lines == Quotes ? "MorpheX Live" : "";
    }

    private void NextQuote_Click(object sender, RoutedEventArgs e)
    {
        ShowQuote(_settings.QuoteIndex + 1);
        Save();
    }

    private void Widget_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_settings.WidgetsLocked || _settings.Design(WidgetKind.Quote).Locked) return;
        if (e.ClickCount == 2) { ShowQuote(_settings.QuoteIndex + 1); Save(); return; }
        DragMove();
        Save();
    }

    private void LockPosition_Click(object sender, RoutedEventArgs e)
    {
        _settings.Design(WidgetKind.Quote).Locked = !_settings.Design(WidgetKind.Quote).Locked;
        UpdateLockState();
        Save();
        (Application.Current as App)?.WidgetService.RefreshLockState();
    }

    public void Reposition()
    {
        Left = _settings.QuoteX;
        Top = _settings.QuoteY;
        ApplyTheme();
        UpdateLockState();
    }

    public void UpdateLockState()
    {
        WidgetStyles.ApplyLockState(this, CardBorder, _settings.WidgetsLocked || _settings.Design(WidgetKind.Quote).Locked);
        LockMenuItem.Header = _settings.Design(WidgetKind.Quote).Locked ? "Unlock Position" : "Lock Position";
    }

    private void ToggleCard_Click(object sender, RoutedEventArgs e)
    {
        _settings.QuoteShowBackground = !_settings.QuoteShowBackground;
        ApplyTheme();
        Save();
    }

    private void ColorPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem item && int.TryParse(item.Tag?.ToString(), out int c))
        {
            _settings.QuoteColorMode = c;
            ApplyTheme();
            Save();
        }
    }

    private void SizePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem item && int.TryParse(item.Tag?.ToString(), out int sz))
        {
            _settings.QuoteFontSize = sz;
            ApplyTheme();
            Save();
        }
    }

    private void FontPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem item && int.TryParse(item.Tag?.ToString(), out int f))
        {
            _settings.Design(WidgetKind.Quote).Font = "";
            _settings.QuoteFontMode = f;
            ApplyTheme();
            Save();
        }
    }

    private void Opacity_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem item && double.TryParse(item.Tag?.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double op))
        {
            _settings.QuoteOpacity = op;
            ApplyTheme();
            Save();
        }
    }

    private void ReloadWidget_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        app?.WidgetService.ReloadWidget(this);
    }

    private void CloseWidget_Click(object sender, RoutedEventArgs e)
    {
        _settings.QuoteEnabled = false;
        Save();
        Close();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _settings.QuoteX = Left;
        _settings.QuoteY = Top;
        Save();
    }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        _settings.QuoteX = Left;
        _settings.QuoteY = Top;
        WidgetWindowHelper.ScheduleWidgetPositionSave(this);
    }

    private void Save()
    {
        var app = (App)Application.Current;
        _ = app.SettingsService.SaveAsync();
    }
}
