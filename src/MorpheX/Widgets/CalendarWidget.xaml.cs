using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using FontFamily = System.Windows.Media.FontFamily;
using Color = System.Windows.Media.Color;
using Colors = System.Windows.Media.Colors;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using VerticalAlignment = System.Windows.VerticalAlignment;
using MorpheX.Core.Configuration;
using MorpheX.Services;
using Application = System.Windows.Application;

namespace MorpheX.Widgets;

public partial class CalendarWidget : Window
{
    private readonly WidgetSettings _settings;
    private DateTime _lastRenderedDay;

    public CalendarWidget(WidgetSettings settings, bool preview = false)
    {
        InitializeComponent();
        _settings = settings;
        if (preview) return;
        Left = settings.CalendarX;
        Top  = settings.CalendarY;

        ApplyTheme();

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        timer.Tick += (_, _) => { var n = DateTime.Now; if (n.Date != _lastRenderedDay) ApplyTheme(); };
        timer.Start();
        Closed += (_, _) => timer.Stop();
        Closing += OnClosing;
    }

    public void RefreshDisplay() => ApplyTheme();

    public void ApplyTheme()
    {
        Background = WidgetWindowHelper.MicroAlphaBrush;
        bool isLight = WidgetStyles.LightCard(_settings, WidgetKind.Calendar);
        WidgetStyles.ApplyCard(CardBorder, _settings, WidgetKind.Calendar);
        MonthYearText.Foreground = isLight
            ? new SolidColorBrush(Color.FromArgb(220, 34, 30, 24))
            : new SolidColorBrush(Color.FromArgb(215, 255, 255, 255));

        Opacity = Math.Clamp(_settings.CalendarOpacity > 0 ? _settings.CalendarOpacity : 1.0, 0.2, 1.0);

        ToggleCardMenu.Header = _settings.CalendarShowBackground ? "Hide background" : "Show background";
        ToggleWeekStartMenu.Header = _settings.CalendarStartOnMonday ? "Start week on Sunday" : "Start week on Monday";

        BuildDayHeaders();
        RenderMonth(DateTime.Now);
        var events = _settings.Design(WidgetKind.Calendar).Items
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(line => (Line: line, Date: line.Length > 10 && DateTime.TryParseExact(line[..10], "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day) ? day : DateTime.MinValue))
            .Where(item => item.Date >= DateTime.Today).OrderBy(item => item.Date).Take(3)
            .Select(item => $"{item.Date:MMM d}   {item.Line[10..].Trim()}");
        Agenda.Text = string.Join("\n", events);
        Agenda.Visibility = Agenda.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BuildDayHeaders()
    {
        bool isLight = WidgetStyles.LightCard(_settings, WidgetKind.Calendar);
        DayHeaders.Children.Clear();
        var headerBrush = isLight
            ? new SolidColorBrush(Color.FromArgb(230, 60, 50, 40))
            : new SolidColorBrush(Color.FromArgb(180, 255, 255, 255));

        var days = _settings.CalendarStartOnMonday
            ? new[] { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" }
            : new[] { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };

        double cellWidth = _settings.CalendarFontSize switch { 0 => 22, 2 => 32, _ => 26 };
        double fsize = _settings.CalendarFontSize switch { 0 => 8, 2 => 11, _ => 9 };

        foreach (var d in days)
        {
            DayHeaders.Children.Add(new TextBlock
            {
                Text = d, FontSize = fsize, FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Segoe UI"),
                Foreground = headerBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center, Width = cellWidth
            });
        }
    }

    private void RenderMonth(DateTime now)
    {
        bool isLight = WidgetStyles.LightCard(_settings, WidgetKind.Calendar);
        _lastRenderedDay = now.Date;
        int style = _settings.Design(WidgetKind.Calendar).StyleIndex;
        MonthYearText.Text = now.ToString(style == 2 ? "dddd, MMMM d" : "MMMM yyyy").ToUpperInvariant();
        DaysGrid.Visibility = DayHeaders.Visibility = style == 2 ? Visibility.Collapsed : Visibility.Visible;
        DaysGrid.Rows = style == 1 ? 1 : 6;
        DaysGrid.Children.Clear();

        if (style == 2) return;
        var firstDay = new DateTime(now.Year, now.Month, 1);
        int startDow = (int)firstDay.DayOfWeek;
        if (_settings.CalendarStartOnMonday)
        {
            startDow = (startDow + 6) % 7; // Sunday becomes 6, Monday becomes 0
        }

        int daysInMonth = DateTime.DaysInMonth(now.Year, now.Month);
        int weekStart = now.Day - (now.Day - 1 + startDow) % 7;
        for (int i = 0; style != 1 && i < startDow; i++) DaysGrid.Children.Add(new TextBlock());

        var todayBg = GetTodayPillBrush(isLight);
        var todayFg = (isLight && _settings.CalendarColorMode == 0)
            ? new SolidColorBrush(Colors.White)
            : new SolidColorBrush(Color.FromRgb(14, 14, 18));

        var regularFg = isLight
            ? new SolidColorBrush(Color.FromArgb(235, 34, 30, 24))
            : new SolidColorBrush(Color.FromArgb(240, 255, 255, 255));
        var weekendFg = isLight
            ? new SolidColorBrush(Color.FromArgb(225, 67, 61, 54))
            : new SolidColorBrush(Color.FromArgb(170, 255, 255, 255));

        double pillSize = _settings.CalendarFontSize switch { 0 => 18, 2 => 26, _ => 22 };
        double fsize = _settings.CalendarFontSize switch { 0 => 9, 2 => 12, _ => 10 };
        double cellWidth = _settings.CalendarFontSize switch { 0 => 22, 2 => 32, _ => 26 };

        for (int position = style == 1 ? weekStart : 1; position <= (style == 1 ? weekStart + 6 : daysInMonth); position++)
        {
            int day = firstDay.AddDays(position - 1).Day;
            if (day == now.Day)
            {
                var b = new Border
                {
                    Width = pillSize, Height = pillSize, CornerRadius = new CornerRadius(pillSize / 2),
                    Background = todayBg,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2)
                };
                b.Child = new TextBlock
                {
                    Text = day.ToString(), FontSize = fsize, FontWeight = FontWeights.Bold,
                    FontFamily = new FontFamily("Segoe UI"),
                    Foreground = todayFg,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center
                };
                DaysGrid.Children.Add(b);
            }
            else
            {
                int col = (startDow + position + 6) % 7;
                bool isWeekend = _settings.CalendarStartOnMonday ? (col == 5 || col == 6) : (col == 0 || col == 6);
                DaysGrid.Children.Add(new TextBlock
                {
                    Text = day.ToString(), FontSize = fsize,
                    FontFamily = new FontFamily("Segoe UI"),
                    Foreground = isWeekend ? weekendFg : regularFg,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                    TextAlignment = TextAlignment.Center, Width = cellWidth, Margin = new Thickness(2, 3, 2, 3)
                });
            }
        }
    }

    private SolidColorBrush GetTodayPillBrush(bool isLight)
    {
        return _settings.CalendarColorMode switch
        {
            1 => new SolidColorBrush(Color.FromRgb(56, 189, 248)),  // Neon Cyan
            2 => new SolidColorBrush(Color.FromRgb(74, 222, 128)),  // Emerald Mint
            3 => new SolidColorBrush(Color.FromRgb(192, 132, 252)), // Cyber Violet
            4 => new SolidColorBrush(Color.FromRgb(251, 146, 60)),  // Sunset Amber
            5 => new SolidColorBrush(Color.FromRgb(251, 113, 133)), // Rose Pink
            _ => isLight ? new SolidColorBrush(Color.FromRgb(30, 34, 42)) : new SolidColorBrush(Colors.White)
        };
    }

    private void ToggleCard_Click(object sender, RoutedEventArgs e)
    {
        _settings.CalendarShowBackground = !_settings.CalendarShowBackground;
        ApplyTheme();
        Save();
    }

    private void ToggleWeekStart_Click(object sender, RoutedEventArgs e)
    {
        _settings.CalendarStartOnMonday = !_settings.CalendarStartOnMonday;
        ApplyTheme();
        Save();
    }

    public void Reposition()
    {
        Left = _settings.CalendarX;
        Top = _settings.CalendarY;
        ApplyTheme();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    { _settings.CalendarX = Left; _settings.CalendarY = Top; Save(); }

    protected override void OnLocationChanged(EventArgs e)
    {
        base.OnLocationChanged(e);
        _settings.CalendarX = Left;
        _settings.CalendarY = Top;
        WidgetWindowHelper.ScheduleWidgetPositionSave(this);
    }

    private void Save()
    { var app = (App)Application.Current; _ = app.SettingsService.SaveAsync(); }
}
