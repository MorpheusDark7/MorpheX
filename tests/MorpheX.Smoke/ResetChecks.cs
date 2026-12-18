using System.IO;
using System.Text.Json;
using MorpheX.Core.Models;
using MorpheX.Core.Services;
using MorpheX.Services;

namespace MorpheX.Smoke;

internal static class ResetChecks
{
    public static async Task RunAsync()
    {
        var folder = Directory.CreateTempSubdirectory("MorpheX-Reset-");
        try
        {
            string Root(string area) => Directory.CreateDirectory(Path.Combine(folder.FullName, area, "MorpheX")).FullName;
            var roaming = Root("Roaming");
            var local = Root("Local");
            var temp = Root("Temp");
            var reset = new FactoryReset(roaming, local, temp);
            var settings = new SettingsService(roaming);
            settings.Settings.General.StartWithWindows = true;
            settings.Settings.Playlist.Enabled = true;
            settings.Settings.Widgets.NotesText = "Test note";
            settings.Settings.Profiles.Add(new DesktopProfile { Name = "Test" });
            await settings.SaveAsync();
            string ticket = $"reset-{Guid.NewGuid():N}.pending";
            string Touch(string root, string path)
            {
                var file = Path.Combine(root, path);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, "fixture");
                return file;
            }
            var original = Touch(folder.FullName, "keep.jpg");
            var unrelated = Touch(roaming, "wallpapers/keep.jpg");
            var id = Guid.NewGuid().ToString("N");
            var data = new[]
            {
                Touch(roaming, "settings.json.v1.bak"), Touch(roaming, "settings.json.pre-layout.bak"),
                Touch(roaming, "settings.corrupt.20260101000000.json"), Touch(roaming, "library.json"),
                Touch(roaming, "library.json.corrupt.20260101000000"), Touch(roaming, "logs/morphex-20260101.log"),
                Touch(roaming, $"wallpapers/{id}.jpg"), Touch(roaming, $"thumbnails/{id}.jpg"),
                Touch(local, $"Typefaces/{id}{id}/face.ttf"), Touch(local, "Fonts/legacy.otf"),
                Touch(roaming, "scene-audio/clip.wav"),
                Touch(roaming, "scenes/example/project.json"), Touch(temp, "Updates/MorpheX-Live-Setup-v1.1.0.exe")
            };
            try { reset.Consume(ticket); throw new InvalidOperationException("Missing ticket accepted."); }
            catch (FileNotFoundException) { }
            if (!data.All(File.Exists)) throw new InvalidOperationException("Unconfirmed reset removed files.");
            var pending = Touch(roaming, ticket);
            File.SetAttributes(data[^1], FileAttributes.ReadOnly);
            try { reset.Consume(ticket); throw new InvalidOperationException("Read-only file accepted."); }
            catch (IOException) { }
            finally { File.SetAttributes(data[^1], FileAttributes.Normal); }
            if (!data.All(File.Exists)) throw new InvalidOperationException("Reset failed preflight too late.");
            reset.Consume(ticket);
            if (data.Any(File.Exists) || File.Exists(pending) || File.Exists(Path.Combine(roaming, "settings.json")) ||
                !File.Exists(original) || !File.Exists(unrelated))
                throw new InvalidOperationException("Incorrect reset boundary.");
            var clean = new SettingsService(roaming);
            await clean.LoadAsync();
            var fresh = new SettingsService(Root("Fresh"));
            await fresh.LoadAsync();
            if (JsonSerializer.Serialize(clean.Settings) != JsonSerializer.Serialize(fresh.Settings))
                throw new InvalidOperationException("Reset did not restore first-run defaults.");
            const string exe = @"C:\Program Files\MorpheX Live\MorpheX.exe";
            if (StartupService.Command(exe, true) != $"\"{exe}\" --minimized" ||
                StartupService.Command(exe, false) != $"\"{exe}\"")
                throw new InvalidOperationException("Start in tray setting was ignored.");
            var library = new LibraryService(roaming);
            await library.LoadAsync();
            if (library.Wallpapers.Count < 4 || library.Wallpapers.Any(w => w.IsFavorite))
                throw new InvalidOperationException("Bundled library not restored.");
            Console.WriteLine("Verified reset boundaries, default settings and library restoration.");
        }
        finally { folder.Delete(true); }
    }
}
