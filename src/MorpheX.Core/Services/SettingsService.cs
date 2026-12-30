using System.Text.Json;
using System.Text.Json.Serialization;
using MorpheX.Core.Configuration;
using MorpheX.Core.Models;
using Serilog;

namespace MorpheX.Core.Services;

public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    private readonly string _settingsPath;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _profileTransitionDepth;

    public AppSettings Settings { get; private set; } = new();

    public event EventHandler? SettingsChanged;

    public SettingsService(string? settingsDirectory = null)
    {
        var dir = settingsDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "MorpheX");
        Directory.CreateDirectory(dir);
        _settingsPath = Path.Combine(dir, "settings.json");
    }

    public async Task LoadAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            if (File.Exists(_settingsPath))
            {
                try
                {
                    var json = await ReadSettingsFileAsync(ct);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                    if (loaded != null)
                    {
                        // Preserve the last settings file from before per-widget layouts.
                        if (!json.Contains("\"designs\"", StringComparison.OrdinalIgnoreCase))
                        {
                            string backup = _settingsPath + ".pre-layout.bak";
                            try { if (!File.Exists(backup)) File.Copy(_settingsPath, backup); }
                            catch (Exception ex) { Log.Warning(ex, "Could not back up legacy settings"); }
                        }
                        if (loaded.SettingsVersion < AppSettings.CurrentSettingsVersion)
                        {
                            // Keep a recoverable copy before applying defaults or a later migration.
                            var backup = $"{_settingsPath}.v{loaded.SettingsVersion}.bak";
                            try { if (!File.Exists(backup)) File.Copy(_settingsPath, backup); }
                            catch (Exception ex) { Log.Warning(ex, "Could not back up previous settings version"); }
                            loaded.SettingsVersion = AppSettings.CurrentSettingsVersion;
                        }
                        Settings = loaded;
                        Log.Information("Settings loaded from {Path}", _settingsPath);
                        return;
                    }
                }
                catch (JsonException ex)
                {
                    BackupInvalidSettingsFile();
                    Log.Warning(ex, "Failed to parse settings file; preserved a backup and using defaults");
                }
            }

            Settings = new AppSettings();
            await SaveInternalAsync(ct);
            Log.Information("Created default settings at {Path}", _settingsPath);
        }
        finally
        {
            _lock.Release();
        }
    }

    // Backup and antivirus tools can hold the file briefly. If it stays unreadable,
    // let the caller stop: saving defaults here would replace the user's profiles.
    private async Task<string> ReadSettingsFileAsync(CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await File.ReadAllTextAsync(_settingsPath, ct);
            }
            catch (Exception ex) when (attempt < 10 && ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == 1) Log.Warning(ex, "Settings file is not readable yet, retrying");
                await Task.Delay(200, ct);
            }
        }
    }

    public async Task SaveAsync(CancellationToken ct = default)
    {
        if (Volatile.Read(ref _profileTransitionDepth) > 0) return;

        await _lock.WaitAsync(ct);
        try
        {
            // Profile switching mutates live settings over several async steps. Defer saves
            // requested by widget closing handlers until the switch commits its final state.
            if (Volatile.Read(ref _profileTransitionDepth) > 0) return;

            await SaveInternalAsync(ct);
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _lock.Release();
        }
    }

    public IDisposable DeferSavesForProfileTransition()
    {
        Interlocked.Increment(ref _profileTransitionDepth);
        return new ProfileTransitionSaveScope(this);
    }

    private void EndProfileTransitionSaveScope() => Interlocked.Decrement(ref _profileTransitionDepth);

    public async Task ResetAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            Settings = new AppSettings();
            await SaveInternalAsync(ct);
            Log.Information("Settings reset to defaults");
            SettingsChanged?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task SaveInternalAsync(CancellationToken ct)
    {
        if (Settings.SettingsVersion > AppSettings.CurrentSettingsVersion)
        {
            Log.Warning("Settings belong to a newer version. Keeping the original file.");
            return;
        }
        Settings.SettingsVersion = AppSettings.CurrentSettingsVersion;
        var active = Settings.Profiles?.FirstOrDefault(p => p.Id == Settings.ActiveProfileId);
        var stored = Settings;
        if (active != null)
        {
            if (Settings.AutosaveProfiles) active.Capture(Settings);
            else stored = Settings.ForStorage(active);
        }

        var json = JsonSerializer.Serialize(stored, JsonOptions);
        var tempPath = _settingsPath + ".tmp";
        await File.WriteAllTextAsync(tempPath, json, ct);
        File.Move(tempPath, _settingsPath, overwrite: true);
    }

    private void BackupInvalidSettingsFile()
    {
        try
        {
            var backupPath = Path.Combine(
                Path.GetDirectoryName(_settingsPath)!,
                $"settings.corrupt.{DateTime.UtcNow:yyyyMMddHHmmss}.json");
            File.Copy(_settingsPath, backupPath, overwrite: false);
            Log.Information("Backed up unreadable settings to {Path}", backupPath);
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Could not back up unreadable settings file");
        }
    }

    private sealed class ProfileTransitionSaveScope : IDisposable
    {
        private SettingsService? _owner;

        public ProfileTransitionSaveScope(SettingsService owner) => _owner = owner;

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.EndProfileTransitionSaveScope();
        }
    }
}
