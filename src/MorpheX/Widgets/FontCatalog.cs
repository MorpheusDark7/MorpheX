using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using MorpheX.Core.Configuration;
using FontFamily = System.Windows.Media.FontFamily;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

namespace MorpheX.Widgets;

internal sealed record FontChoice(string Key, string Name, FontFamily Family, string Category);

internal static partial class WidgetFonts
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MorpheX", "Typefaces");
    private static readonly Dictionary<string, FontFamily> Resolved = new();
    // Resolve a single saved face at login. The full list is only checked when the picker opens.
    private static readonly Lazy<Dictionary<string, FontFamily>> Installed = new(() =>
        Fonts.SystemFontFamilies.DistinctBy(f => f.Source).ToDictionary(f => f.Source));
    private static readonly Lazy<List<FontChoice>> SystemFaces = new(() =>
        Installed.Value.Values.Where(IsTextFamily).OrderBy(f => f.Source)
            .Select(f => new FontChoice("system:" + f.Source, f.Source, f, "Windows")).ToList());

    private static bool SupportsText(GlyphTypeface face)
    {
        if (face.Symbol) return false;
        // Icon fonts may advertise Unicode but map only private-use characters.
        var map = face.CharacterToGlyphMap;
        foreach (char c in "0123456789:ABCDEFGHIJKLMNOPQRSTUVWXYZ")
            if (!map.TryGetValue(c, out ushort glyph) || glyph == 0) return false;
        return true;
    }

    private static bool IsTextFamily(FontFamily family)
    {
        try
        {
            var face = new Typeface(family, System.Windows.FontStyles.Normal, System.Windows.FontWeights.Normal,
                System.Windows.FontStretches.Normal);
            return face.TryGetGlyphTypeface(out var glyphs) && SupportsText(glyphs);
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "Skipping unreadable typeface");
            return false;
        }
    }

    public static WidgetFont[] Choices(WidgetKind kind) => kind switch
    {
        WidgetKind.Day => Day,
        WidgetKind.Quote => Quote,
        _ => Clock
    };

    public static IEnumerable<FontChoice> Browse(WidgetKind kind)
    {
        foreach (var item in Choices(kind))
            yield return new("preset:" + item.Id, item.Name, item.Family, item.Id switch
            {
                10 or 17 or 18 or 19 or 21 or 22 or 23 or 24 or 25 or 28 => "Futuristic",
                29 or 30 or 31 or 32 or 33 => "Retro",
                11 or 16 or 26 => "Elegant",
                _ => "Essentials"
            });
        if (Directory.Exists(Folder))
            foreach (var dir in Directory.EnumerateDirectories(Folder))
                if (Imported(Path.GetFileName(dir)) is { } choice) yield return choice;
        foreach (var choice in SystemFaces.Value) yield return choice;
    }

    private static FontChoice? Imported(string id)
    {
        if (id.Length != 64 || !id.All(Uri.IsHexDigit)) return null;
        try
        {
            var dir = new Uri(Path.Combine(Folder, id) + Path.DirectorySeparatorChar);
            var face = Fonts.GetFontFamilies(dir).FirstOrDefault();
            if (face == null || !IsTextFamily(face)) return null;
            return new("local:" + id, face.FamilyNames.Values.FirstOrDefault() ?? "Imported", face, "Imported");
        }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Cannot load imported font"); return null; }
    }

    public static FontChoice Import(string path)
    {
        var file = new FileInfo(path);
        string ext = file.Extension.ToLowerInvariant();
        if (ext is not (".otf" or ".ttf") || file.Length is <= 0 or > 32 * 1024 * 1024)
            throw new InvalidDataException("Choose a TTF or OTF font up to 32 MB.");
        using var input = file.OpenRead();
        if (!SupportsText(new GlyphTypeface(new Uri(file.FullName))))
            throw new InvalidDataException("Choose a text font with A–Z, digits and a colon.");
        string id = Convert.ToHexString(SHA256.HashData(input));
        var folder = Directory.CreateDirectory(Path.Combine(Folder, id));
        string output = Path.Combine(folder.FullName, "face" + ext);
        if (!File.Exists(output))
        {
            input.Position = 0;
            using var stream = new FileStream(output, FileMode.CreateNew);
            input.CopyTo(stream);
        }
        return Imported(id) ?? throw new InvalidDataException("Windows could not read this font.");
    }

    public static FontFamily Face(string key, FontFamily fallback)
    {
        if (string.IsNullOrEmpty(key)) return fallback;
        if (Resolved.TryGetValue(key, out var cached)) return cached;
        FontFamily? family = null;
        if (key.StartsWith("local:")) family = Imported(key[6..])?.Family;
        if (key.StartsWith("system:") && Installed.Value.TryGetValue(key[7..], out var installed) && IsTextFamily(installed))
            family = installed;
        if (key.StartsWith("preset:") && int.TryParse(key[7..], out int id)) family = Resolve(Clock, id);
        return family == null ? fallback : Resolved[key] = family;
    }

    public static Brush Ink(WidgetDesign style, Brush fallback)
    {
        static Color? Parse(string value) => value?.Length == 7 && value[0] == '#' && value.Skip(1).All(Uri.IsHexDigit)
            ? (Color)System.Windows.Media.ColorConverter.ConvertFromString(value) : null;
        if (style.AutoContrast && Parse(style.SampledInk) is Color contrast) return new SolidColorBrush(contrast);
        var ink = Parse(style.Ink);
        if (Parse(style.Gradient) is Color end)
            return new LinearGradientBrush(ink ?? (fallback as SolidColorBrush)?.Color ?? Colors.White, end, 90);
        return ink is Color start ? new SolidColorBrush(start) : fallback;
    }
}
