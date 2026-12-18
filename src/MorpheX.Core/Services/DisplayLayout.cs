using System.Drawing;
using MorpheX.Core.Models;
using MorpheX.Core.Configuration;

namespace MorpheX.Core.Services;

public static class DisplayLayout
{
    // Coordinates are physical pixels. The primary display need not be top left.
    public static Rectangle SpanBounds(IReadOnlyList<MonitorInfo> monitors)
    {
        if (monitors.Count == 0) return Rectangle.Empty;
        var bounds = monitors[0].Bounds;
        for (int i = 1; i < monitors.Count; i++)
            bounds = Rectangle.Union(bounds, monitors[i].Bounds);
        return bounds;
    }

    public static IEnumerable<(string DeviceId, string WallpaperId)> RestoreTargets(
        IReadOnlyList<MonitorInfo> monitors, AppSettings settings)
    {
        var saved = settings.MonitorAssignments;
        var mode = settings.Display.PlacementMode;
        if (mode.Equals("Span", StringComparison.OrdinalIgnoreCase))
        {
            // A cleared span is different from a legacy layout without a span entry.
            string? id = saved.TryGetValue(IWallpaperService.SpanDeviceId, out var span)
                ? span.WallpaperId : saved.Values.FirstOrDefault(a => a.WallpaperId != null)?.WallpaperId;
            if (monitors.Count > 0 && !string.IsNullOrEmpty(id)) yield return (IWallpaperService.SpanDeviceId, id);
            yield break;
        }

        bool mirror = mode.Equals("Duplicate", StringComparison.OrdinalIgnoreCase);
        string? shared = settings.Display.MirroredWallpaperId;
        if (mirror && shared == null)
            shared = monitors.OrderByDescending(m => m.IsPrimary)
                .Select(m => saved.GetValueOrDefault(m.DeviceId)?.WallpaperId)
                .FirstOrDefault(id => !string.IsNullOrEmpty(id));
        foreach (var monitor in monitors)
        {
            var id = mirror ? shared : saved.GetValueOrDefault(monitor.DeviceId)?.WallpaperId;
            if (!string.IsNullOrEmpty(id)) yield return (monitor.DeviceId, id);
        }
    }
}
