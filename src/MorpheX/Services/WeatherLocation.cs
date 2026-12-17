using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using MorpheX.Views;
using Windows.Devices.Geolocation;

namespace MorpheX.Services;

internal sealed record WeatherLocation(double Latitude, double Longitude, string Name)
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(10) };

    public static async Task<WeatherLocation?> FromWindowsAsync(Window owner)
    {
        if (!ModernDialogWindow.Confirm("Weather", "Use Windows location once?",
            "MorpheX will save approximate coordinates in this profile and send them to Open-Meteo for forecasts every 30 minutes while Weather is on. You can clear the location in Widgets.",
            "Use location", "Cancel", owner: owner))
            return null;

        if (await Geolocator.RequestAccessAsync() != GeolocationAccessStatus.Allowed)
            return null;

        var locator = new Geolocator { DesiredAccuracyInMeters = 3000 };
        var position = await locator.GetGeopositionAsync(TimeSpan.FromMinutes(15), TimeSpan.FromSeconds(12));
        var point = position.Coordinate.Point.Position;
        return new(Math.Round(point.Latitude, 2), Math.Round(point.Longitude, 2), "Windows location");
    }

    public static async Task<WeatherLocation?> SearchAsync(string query)
    {
        var parts = query.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length == 2 &&
            double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double lat) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double lon))
        {
            if (!double.IsFinite(lat) || !double.IsFinite(lon) || Math.Abs(lat) > 90 || Math.Abs(lon) > 180)
                return null;
            return new(Math.Round(lat, 2), Math.Round(lon, 2), FormattableString.Invariant($"{lat:F2}, {lon:F2}"));
        }

        var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(query)}&count=1&language=en&format=json";
        using var doc = JsonDocument.Parse(await Client.GetStringAsync(url));
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
            return null;

        var first = results[0];
        string name = first.GetProperty("name").GetString() ?? query;
        if (first.TryGetProperty("country", out var country))
            name += $", {country.GetString()}";
        return new(Math.Round(first.GetProperty("latitude").GetDouble(), 2),
            Math.Round(first.GetProperty("longitude").GetDouble(), 2), name);
    }
}
