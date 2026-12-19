using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MorpheX.Core.Configuration;
using MorpheX.Core.Services;
using K = MorpheX.Core.Configuration.WidgetKind;

namespace MorpheX.Widgets;

// Reuse the actual widget layout. Only its content is mounted in the editor.
// No Show(), desktop handle, running timers, counters, audio sessions or forecast requests.
internal sealed class WidgetPreview
{
    private readonly WidgetKind _kind;
    private readonly WidgetSettings _settings;
    private readonly Window _template;
    private readonly Border _host = new();

    internal WidgetPreview(WidgetKind kind, WidgetSettings settings, ImageSource? photo)
    {
        (_kind, _settings) = (kind, settings);
        _template = kind switch
        {
            K.Clock => new ClockWidget(settings, preview: true),
            K.Day => new DayWidget(settings, preview: true),
            K.Calendar => new CalendarWidget(settings, preview: true),
            K.Media => new MediaWidget(settings, preview: true),
            K.Notes => new NotesWidget(settings, preview: true),
            K.SystemMonitor => new SystemMonitorWidget(settings, preview: true),
            K.Weather => new WeatherWidget(settings, preview: true),
            K.Quote => new QuoteWidget(settings, preview: true),
            _ => new UtilityWidget(kind, settings, preview: true) { ExamplePhoto = photo }
        };
        // WPF registers a Window at construction even when it has never been shown.
        var body = (FrameworkElement)_template.Content;
        _template.Content = null;
        _template.Close();
        _host.Child = body;
    }

    internal bool Matches(WidgetKind kind, WidgetSettings settings) => _kind == kind && _settings == settings;

    internal FrameworkElement Render()
    {
        switch (_template)
        {
            case ClockWidget clock: clock.RefreshFormat(); break;
            case DayWidget day: day.RefreshDisplay(); break;
            case CalendarWidget calendar: calendar.RefreshDisplay(); break;
            case QuoteWidget quote: quote.RenderQuote(preview: true); break;
            case WeatherWidget weather:
                weather.ApplyCustomizations();
                weather.LocationText.Text = string.IsNullOrWhiteSpace(_settings.WeatherLocationName)
                    ? "Sample forecast" : _settings.WeatherLocationName + " · Sample";
                break;
            case NotesWidget notes:
                notes.RefreshDisplay();
                notes.NoteText.Text = string.IsNullOrEmpty(_settings.NotesText) ? "A new idea for today" : _settings.NotesText;
                _host.Width = Math.Max(140, _settings.NotesWidth);
                _host.Height = Math.Max(100, _settings.NotesHeight);
                break;
            case MediaWidget media:
                _host.Width = Math.Max(240, _settings.MediaWidth);
                _host.Height = Math.Max(110, _settings.MediaHeight);
                media.RenderSample();
                break;
            case SystemMonitorWidget monitor:
                monitor.RefreshDisplay();
                if (_settings.Design(_kind).StyleIndex == 2)
                    foreach (var value in new[] { 18, 29, 14, 47, 31, 65, 22 })
                        monitor.ApplyMetrics(new SystemMetrics { CpuPercent = value, RamPercent = 60 - value / 3,
                            GpuPercent = value / 2, DiskPercent = value / 4 });
                monitor.ApplyMetrics(new SystemMetrics { CpuPercent = 18, RamPercent = 42, GpuPercent = 7, DiskPercent = 12 });
                break;
            case UtilityWidget utility: utility.Refresh(); break;
        }
        _host.Opacity = _template.Opacity;
        var scale = _kind is K.Notes or K.Media ? 1 : Math.Clamp(_settings.Design(_kind).Scale, .35, 3);
        _host.LayoutTransform = new ScaleTransform(scale, scale);
        return _host;
    }
}
