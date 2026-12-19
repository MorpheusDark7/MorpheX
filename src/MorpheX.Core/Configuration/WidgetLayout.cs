namespace MorpheX.Core.Configuration;

// Values are persisted in profiles. Keep the names stable across releases.
public enum WidgetKind
{
    Clock, Day, Media, Calendar, Notes, Weather, SystemMonitor, Quote,
    Focus, Countdown, Tasks, Launcher, Battery, Network, Photos
}

public enum ClockLayout { Classic, Stacked, Minimal, Editorial, Horizon, Flip, Ring, Digital }

public sealed class WidgetDesign
{
    public double Scale { get; set; } = 1;
    public bool Locked { get; set; }
    public bool PassThrough { get; set; }
    public string Group { get; set; } = "";
    public string Monitor { get; set; } = "";
    public string Font { get; set; } = "";
    public string MinuteFont { get; set; } = "";
    public string DateFont { get; set; } = "";
    public int Weight { get; set; }
    public double? Tracking { get; set; }
    public double LineGap { get; set; }
    public bool Vertical { get; set; }
    public bool AutoContrast { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public string SampledInk { get; set; } = "";
    public string Ink { get; set; } = "";
    public string Gradient { get; set; } = "";
    public double Outline { get; set; }
    public double Shadow { get; set; }
    public double Radius { get; set; } = 14;
    public string PanelColor { get; set; } = "";
    public string PanelEnd { get; set; } = "";
    public bool PanelBorder { get; set; } = true;
    public bool HidePanel { get; set; }
    public int StyleIndex { get; set; }
    public double PanelOpacity { get; set; } = 1;
    public ClockLayout Layout { get; set; }
    public string TimeZone { get; set; } = "";
    public string Separator { get; set; } = ":";
    public string DateFormat { get; set; } = "";
    public bool PadHours { get; set; } = true;
    public double MinuteOpacity { get; set; } = 1;
    public double DateOpacity { get; set; } = 1;
    public string CustomQuotes { get; set; } = "";
    public int RotationMinutes { get; set; }
    public bool Forecast { get; set; }
    public bool Compact { get; set; }

    // Additional utility widgets use these fields instead of the legacy positions.
    public bool Visible { get; set; }
    public double X { get; set; } = 100;
    public double Y { get; set; } = 120;
    public string Title { get; set; } = "";
    public DateTimeOffset? Target { get; set; }
    public int Minutes { get; set; } = 25;
    public int PausedSeconds { get; set; }
    public bool Break { get; set; }
    public string Items { get; set; } = "";
    public int PhotoSeconds { get; set; } = 60;
    public WidgetDesign Copy() => (WidgetDesign)MemberwiseClone();
}

public sealed record WidgetCopy(WidgetKind Kind, WidgetSettings Options)
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
}

public sealed partial class WidgetSettings
{
    public Dictionary<WidgetKind, WidgetDesign> Designs { get; set; } = [];
    public List<WidgetCopy> Copies { get; set; } = [];
    public List<string> FavoriteFonts { get; set; } = [];

    // Older layouts combine a size preset with independent drag scaling. Keep the
    // preset intact so opening the editor never rewrites font metrics or padding.
    public double BaseSizePercent(WidgetKind kind) => kind switch
    {
        WidgetKind.Clock => 100d / 64 * (ClockFontSize switch { 0 => 40, 2 => 88, 3 => 112, 4 => 140, _ => 64 }),
        WidgetKind.Day => 100d / 64 * (DayFontSize switch { 0 => 42, 2 => 86, 3 => 110, 4 => 140, 5 => 180, _ => 64 }),
        WidgetKind.SystemMonitor => 100d / 56 * (SysMonSize switch { 0 => 44, 2 => 72, 3 => 90, _ => 56 }),
        WidgetKind.Calendar => 100d / 26 * (CalendarFontSize switch { 0 => 22, 2 => 32, _ => 26 }),
        WidgetKind.Quote => 100d / 13 * (QuoteFontSize switch { 0 => 11, 2 => 16, _ => 13 }),
        WidgetKind.Weather => WeatherScale switch { 0 => 85, 2 => 120, _ => 100 },
        _ => 100
    };

    public WidgetDesign Design(WidgetKind kind)
    {
        if (!Designs.TryGetValue(kind, out var style) || style == null)
            Designs[kind] = style = new();
        return style;
    }

    // All original settings are scalars or strings. Clone mutable additions explicitly
    // so an edit cannot leak between profiles or into a duplicated widget.
    public WidgetSettings Snapshot(bool includeCopies = true)
    {
        var result = (WidgetSettings)MemberwiseClone();
        result.CopyLayout(this, includeCopies);
        return result;
    }

    private void CopyLayout(WidgetSettings source, bool includeCopies)
    {
        Designs = source.Designs.ToDictionary(x => x.Key, x => x.Value.Copy());
        FavoriteFonts = [.. source.FavoriteFonts];
        Copies = includeCopies ? source.Copies.Select(c => c with { Options = c.Options.Snapshot(false) }).ToList() : [];
    }

    public bool Enabled(WidgetKind kind) => kind switch
    {
        WidgetKind.Clock => ClockEnabled,
        WidgetKind.Day => DayEnabled,
        WidgetKind.Media => MediaEnabled,
        WidgetKind.Notes => NotesEnabled,
        WidgetKind.Calendar => CalendarEnabled,
        WidgetKind.Quote => QuoteEnabled,
        WidgetKind.Weather => WeatherEnabled,
        WidgetKind.SystemMonitor => SystemMonitorEnabled,
        _ => Designs.TryGetValue(kind, out var d) && d.Visible
    };

    public void Enable(WidgetKind kind, bool value)
    {
        switch (kind)
        {
            case WidgetKind.Clock: ClockEnabled = value; break;
            case WidgetKind.Day: DayEnabled = value; break;
            case WidgetKind.Media: MediaEnabled = value; break;
            case WidgetKind.Notes: NotesEnabled = value; break;
            case WidgetKind.Calendar: CalendarEnabled = value; break;
            case WidgetKind.Quote: QuoteEnabled = value; break;
            case WidgetKind.Weather: WeatherEnabled = value; break;
            case WidgetKind.SystemMonitor: SystemMonitorEnabled = value; break;
            default: Design(kind).Visible = value; break;
        }
    }

    public (double X, double Y) Position(WidgetKind kind) => kind switch
    {
        WidgetKind.Clock => (ClockX, ClockY),
        WidgetKind.Day => (DayX, DayY),
        WidgetKind.Media => (MediaX, MediaY),
        WidgetKind.Notes => (NotesX, NotesY),
        WidgetKind.Calendar => (CalendarX, CalendarY),
        WidgetKind.Quote => (QuoteX, QuoteY),
        WidgetKind.Weather => (WeatherX, WeatherY),
        WidgetKind.SystemMonitor => (SystemMonitorX, SystemMonitorY),
        _ => (Design(kind).X, Design(kind).Y)
    };

    public void Move(WidgetKind kind, double x, double y)
    {
        switch (kind)
        {
            case WidgetKind.Clock: (ClockX, ClockY) = (x, y); break;
            case WidgetKind.Day: (DayX, DayY) = (x, y); break;
            case WidgetKind.Media: (MediaX, MediaY) = (x, y); break;
            case WidgetKind.Notes: (NotesX, NotesY) = (x, y); break;
            case WidgetKind.Calendar: (CalendarX, CalendarY) = (x, y); break;
            case WidgetKind.Quote: (QuoteX, QuoteY) = (x, y); break;
            case WidgetKind.Weather: (WeatherX, WeatherY) = (x, y); break;
            case WidgetKind.SystemMonitor: (SystemMonitorX, SystemMonitorY) = (x, y); break;
            default: (Design(kind).X, Design(kind).Y) = (x, y); break;
        }
    }
}
