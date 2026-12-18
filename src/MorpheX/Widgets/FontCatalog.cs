using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using MorpheX.Core.Configuration;
using FontFamily = System.Windows.Media.FontFamily;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;

namespace MorpheX.Widgets;

internal sealed record FontChoice(string Key, string Name, FontFamily Family, string Category,
    bool SupportsTime = true, bool UppercaseOnly = false);

internal static partial class WidgetFonts
{
    internal static string Folder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MorpheX", "Typefaces");
    private static readonly Dictionary<string, FontChoice> Resolved = new();
    // Resolve a single saved face at login. The full list is only checked when the picker opens.
    private static readonly Lazy<Dictionary<string, FontFamily>> Installed = new(() =>
        Fonts.SystemFontFamilies.DistinctBy(f => f.Source).ToDictionary(f => f.Source));
    private static readonly Lazy<List<FontChoice>> SystemFaces = new(() =>
        Installed.Value.Values.OrderBy(f => f.Source)
            .Select(f => Describe("system:" + f.Source, f.Source, f, "Windows")).OfType<FontChoice>().ToList());

    private static bool Covers(GlyphTypeface face, string characters)
    {
        if (face.Symbol) return false;
        // Icon fonts may advertise Unicode but map only private-use characters.
        var map = face.CharacterToGlyphMap;
        foreach (char c in characters)
            if (!map.TryGetValue(c, out ushort glyph) || glyph == 0) return false;
        return true;
    }

    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private static FontChoice? Describe(string key, string name, FontFamily family, string category)
    {
        try
        {
            var face = new Typeface(family, System.Windows.FontStyles.Normal, System.Windows.FontWeights.Normal,
                System.Windows.FontStretches.Normal);
            if (!face.TryGetGlyphTypeface(out var glyphs) || !Covers(glyphs, Alphabet)) return null;
            return new(key, name, family, category, Covers(glyphs, "0123456789:"),
                !glyphs.CharacterToGlyphMap.TryGetValue('a', out var lower) || lower == 0);
        }
        catch (Exception ex)
        {
            Serilog.Log.Debug(ex, "Skipping unreadable typeface");
            return null;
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
                if (Imported(Path.GetFileName(dir)) is { } choice && (kind != WidgetKind.Clock || choice.SupportsTime))
                    yield return choice;
        foreach (var choice in SystemFaces.Value)
            if (kind != WidgetKind.Clock || choice.SupportsTime) yield return choice;
    }

    private static FontChoice? Imported(string id)
    {
        if (id.Length != 64 || !id.All(Uri.IsHexDigit)) return null;
        try
        {
            var dir = new Uri(Path.Combine(Folder, id) + Path.DirectorySeparatorChar);
            var face = Fonts.GetFontFamilies(dir).FirstOrDefault();
            return face == null ? null : Describe("local:" + id, face.FamilyNames.Values.FirstOrDefault() ?? "Imported", face, "Imported");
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
        if (!Covers(new GlyphTypeface(new Uri(file.FullName)), Alphabet))
            throw new InvalidDataException("Choose a text font with the letters A–Z.");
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

    private static FontChoice? Lookup(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (Resolved.TryGetValue(key, out var cached)) return cached;
        FontChoice? choice = null;
        if (key.StartsWith("local:")) choice = Imported(key[6..]);
        if (key.StartsWith("system:") && Installed.Value.TryGetValue(key[7..], out var installed))
            choice = Describe(key, installed.Source, installed, "Windows");
        if (key.StartsWith("preset:") && int.TryParse(key[7..], out int id))
            choice = new(key, key, Resolve(Clock, id), "Preset");
        if (choice != null) Resolved[key] = choice;
        return choice;
    }

    public static FontFamily Face(string key, FontFamily fallback, bool requireTime = false)
    {
        var choice = Lookup(key);
        return choice == null || (requireTime && !choice.SupportsTime) ? fallback : choice.Family;
    }

    // Uppercase display fonts must not change the text stored in a profile.
    public static string DisplayText(string key, string text) =>
        Lookup(key)?.UppercaseOnly == true ? text.ToUpperInvariant() : text;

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
