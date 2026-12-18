using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using MorpheX.Core.Services;

namespace MorpheX.Services;

// Run only in the replacement process, before loading settings, fonts or file logging.
// No path comes from a profile, library manifest or command-line argument.
internal sealed class FactoryReset(string roaming, string local, string temp)
{
    private const string RequestKey = "MORPHEX_RESET_REQUEST";

    private static FactoryReset Current() => new(
        AppDirectory(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)),
        AppDirectory(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),
        AppDirectory(Path.GetTempPath()));

    private static string AppDirectory(string root)
    {
        if (!Path.IsPathFullyQualified(root)) throw new IOException("Missing application data directory.");
        return Path.Combine(root, "MorpheX");
    }

    public static void StartReplacement()
    {
        var data = Current();
        data.CollectFiles(); // Preflight links and access before closing the app.
        var exe = Environment.ProcessPath ?? throw new IOException("Missing application path.");
        var start = new ProcessStartInfo(exe) { UseShellExecute = false };
        var nonce = Guid.NewGuid().ToString("N");
        start.Environment[RequestKey] = $"{Environment.ProcessId}:{nonce}";
        string ticket = data.TicketPath($"reset-{nonce}.pending");
        using (File.Open(ticket, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        try
        {
            using var child = Process.Start(start) ?? throw new IOException("Failed to restart.");
        }
        catch
        {
            File.Delete(ticket);
            throw;
        }
    }

    public static string? WaitForShutdown()
    {
        string? request = Environment.GetEnvironmentVariable(RequestKey);
        if (request == null) return null;
        Environment.SetEnvironmentVariable(RequestKey, null);
        if (request.Split(':') is not [var id, var token] || !int.TryParse(id, out var pid) ||
            !Guid.TryParseExact(token, "N", out var nonce)) throw new IOException("Invalid reset request.");
        try
        {
            using var previous = Process.GetProcessById(pid);
            if (!previous.WaitForExit(15000)) throw new IOException("MorpheX is still running.");
        }
        catch (ArgumentException) { } // The parent has already exited.
        return $"reset-{nonce:N}.pending";
    }

    public static void Complete(string ticket, StartupService startup)
    {
        var data = Current();
        data.Consume(ticket);
        startup.Unregister();
        if (startup.IsRegistered) throw new IOException("Startup registration is still active.");
    }

    private string TicketPath(string name) => Path.Combine(roaming, name);

    internal void Consume(string ticket)
    {
        if (!Regex.IsMatch(ticket, @"\Areset-[a-f0-9]{32}\.pending\z"))
            throw new IOException("Invalid reset ticket.");
        var files = CollectFiles();
        // A stale file on its own can never trigger a reset on a normal launch.
        using (new FileStream(TicketPath(ticket), FileMode.Open, FileAccess.Read,
                              FileShare.None, 1, FileOptions.DeleteOnClose)) { }
        foreach (var entry in files)
        {
            if (entry is DirectoryInfo dir && dir.EnumerateFileSystemInfos().Any()) continue;
            entry.Delete();
        }
    }

    private List<FileSystemInfo> CollectFiles()
    {
        var files = new List<FileSystemInfo>();
        foreach (var root in new[] { roaming, local, temp })
        {
            if (!Path.IsPathFullyQualified(root) || Path.GetFileName(root) != "MorpheX")
                throw new IOException("Unexpected application data location.");
            CheckDirectory(root);
        }
        AddFiles(roaming, @"settings\.json(\.tmp|\.pre-layout\.bak|\.v\d+\.bak)?|settings\.corrupt\.\d+\.json|library\.json(\.tmp|\.corrupt\.\d+)?");
        AddFiles(Path.Combine(roaming, "wallpapers"), @"[a-f0-9]{32}\.[a-z0-9]+");
        AddFiles(Path.Combine(roaming, "thumbnails"), @"[a-f0-9]{32}\.(jpg|png)");
        AddFiles(Path.Combine(roaming, "logs"), @"morphex-.*\.log");
        AddFiles(Path.Combine(local, "Fonts"), @".+\.(ttf|otf)");
        AddFiles(Path.Combine(temp, "Updates"), @"MorpheX-Live-Setup-v\d+\.\d+\.\d+\.exe");
        var fonts = Path.Combine(local, "Typefaces");
        if (CheckDirectory(fonts))
            foreach (var dir in Directory.EnumerateDirectories(fonts))
                if (Regex.IsMatch(Path.GetFileName(dir), @"\A[a-fA-F0-9]{64}\z"))
                {
                    AddFiles(dir, @"face\.(ttf|otf)");
                    files.Add(new DirectoryInfo(dir));
                }

        // Older builds extracted scenes and soundtracks into these private caches.
        AddCache(Path.Combine(roaming, "scenes"));
        AddCache(Path.Combine(roaming, "scene-audio"));
        return files;

        void AddCache(string dir)
        {
            if (!CheckDirectory(dir)) return;
            AddFiles(dir, ".*");
            foreach (var sub in Directory.EnumerateDirectories(dir)) AddCache(sub);
            files.Add(new DirectoryInfo(dir));
        }

        void AddFiles(string dir, string pattern)
        {
            if (!CheckDirectory(dir)) return;
            var match = new Regex(@"\A(?:" + pattern + @")\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            foreach (var file in Directory.EnumerateFiles(dir))
            {
                if (!match.IsMatch(Path.GetFileName(file))) continue;
                if ((File.GetAttributes(file) & (FileAttributes.ReparsePoint | FileAttributes.ReadOnly)) != 0)
                    throw new IOException("An app file is linked or read-only.");
                files.Add(new FileInfo(file));
            }
        }
    }

    private static bool CheckDirectory(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
                throw new IOException("Unexpected app data folder or link.");
            return true;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }
}
