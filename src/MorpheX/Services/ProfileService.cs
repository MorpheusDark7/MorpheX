using System.IO;
using MorpheX.Core.Configuration;
using MorpheX.Core.Models;
using MorpheX.Core.Services;
using Serilog;

namespace MorpheX.Services;

public sealed class ProfileService
{
    private readonly SettingsService _settingsService;
    private readonly SemaphoreSlim _applyLock = new(1, 1);
    private AppSettings Settings => _settingsService.Settings;

    public event EventHandler? ProfilesChanged;

    public IReadOnlyList<DesktopProfile> Profiles => Settings.Profiles;
    public string? ActiveProfileId => Settings.ActiveProfileId;

    public ProfileService(SettingsService settingsService)
    {
        _settingsService = settingsService;
        EnsureDefaultProfileExists();
        SanitizeProfiles();
        MigrateLegacyProfiles();
    }

    private void EnsureDefaultProfileExists()
    {
        if (Settings.Profiles == null || Settings.Profiles.Count == 0)
        {
            Settings.Profiles ??= new List<DesktopProfile>();
            var defaultProfile = new DesktopProfile
            {
                Name = "Default Setup",
                Widgets = DesktopProfile.CloneWidgetSettings(Settings.Widgets),
                IncludeWallpaper = true,
                SchemaVersion = DesktopProfile.CurrentSchemaVersion
            };

            PopulateProfileWallpapers(defaultProfile);

            Settings.Profiles.Add(defaultProfile);
            Settings.ActiveProfileId = defaultProfile.Id;
            _ = _settingsService.SaveAsync();
        }
    }

    private void SanitizeProfiles()
    {
        if (Settings.Profiles == null) return;
        bool modified = false;

        foreach (var profile in Settings.Profiles)
        {
            profile.MonitorWallpapers ??= new Dictionary<string, string>();
            profile.Widgets ??= new WidgetSettings();

            bool hasSpan = profile.MonitorWallpapers.ContainsKey(MorpheX.Core.Services.WallpaperService.SpanDeviceId);
            int nonSpanCount = profile.MonitorWallpapers.Keys.Count(k => k != MorpheX.Core.Services.WallpaperService.SpanDeviceId);

            // Clean up old profiles where SPAN was erroneously included alongside physical monitors
            if (hasSpan && nonSpanCount > 0)
            {
                profile.MonitorWallpapers.Remove(MorpheX.Core.Services.WallpaperService.SpanDeviceId);
                profile.PlacementMode = "PerDisplay";
                modified = true;
            }
            else if (hasSpan && nonSpanCount == 0)
            {
                profile.PlacementMode = "Span";
            }
            else if (string.IsNullOrEmpty(profile.PlacementMode))
            {
                profile.PlacementMode = "PerDisplay";
            }

            if (profile.WallpaperSettings != null)
            {
                profile.WallpaperSettings.Display ??= new DisplaySettings();
                profile.WallpaperSettings.Playback ??= new PlaybackSettings();
                profile.WallpaperSettings.Audio ??= new AudioSettings();
                profile.WallpaperSettings.Performance ??= new PerformanceSettings();
                profile.WallpaperSettings.Effects ??= new WallpaperEffectsSettings();
                profile.WallpaperSettings.AmbientDim ??= new AmbientDimSettings();
                profile.WallpaperSettings.Playlist ??= new PlaylistSettings();
                profile.WallpaperSettings.MonitorAssignments ??= new Dictionary<string, MonitorAssignment>();
            }
        }

        if (modified)
        {
            _ = _settingsService.SaveAsync();
        }
    }

    private void PopulateProfileWallpapers(DesktopProfile profile)
    {
        profile.WallpaperSettings = DesktopProfile.CaptureWallpaperSettings(Settings);
        profile.SchemaVersion = DesktopProfile.CurrentSchemaVersion;
        DesktopProfile.SyncLegacyWallpaperFields(profile);
    }

    private void CaptureProfileFromCurrentSetup(DesktopProfile profile)
    {
        profile.Widgets = DesktopProfile.CloneWidgetSettings(Settings.Widgets);
        PopulateProfileWallpapers(profile);
        profile.UpdatedAt = DateTimeOffset.UtcNow;
    }

    private static string NormalizePlacementMode(string? mode, Dictionary<string, string>? savedWallpapers = null)
    {
        if (savedWallpapers?.Count == 1 && savedWallpapers.ContainsKey(WallpaperService.SpanDeviceId))
            return "Span";

        if (string.Equals(mode, "Span", StringComparison.OrdinalIgnoreCase)) return "Span";
        if (string.Equals(mode, "Duplicate", StringComparison.OrdinalIgnoreCase)) return "Duplicate";
        return "PerDisplay";
    }

    private void MigrateLegacyProfiles()
    {
        if (Settings.Profiles == null) return;

        bool changed = false;
        var currentWallpaperSettings = DesktopProfile.CaptureWallpaperSettings(Settings);

        foreach (var profile in Settings.Profiles)
        {
            // Older widgets-only profiles keep their last saved scene, if any.
            if (!profile.IncludeWallpaper)
            {
                profile.IncludeWallpaper = true;
                changed = true;
            }

            if (profile.SchemaVersion >= DesktopProfile.CurrentSchemaVersion && profile.WallpaperSettings != null)
                continue;

            var migrated = profile.Id == Settings.ActiveProfileId ? currentWallpaperSettings : new ProfileWallpaperSettings();
            if (profile.Id != Settings.ActiveProfileId)
            {
                migrated.Display.PlacementMode = NormalizePlacementMode(profile.PlacementMode, profile.MonitorWallpapers);
                foreach (var entry in profile.MonitorWallpapers)
                    migrated.MonitorAssignments[entry.Key] = new MonitorAssignment { WallpaperId = entry.Value };
            }

            profile.WallpaperSettings = migrated;
            profile.SchemaVersion = DesktopProfile.CurrentSchemaVersion;
            DesktopProfile.SyncLegacyWallpaperFields(profile);
            changed = true;
        }

        if (changed)
        {
            Log.Information("Migrated desktop profiles to schema {SchemaVersion}; existing widget and wallpaper choices were retained",
                DesktopProfile.CurrentSchemaVersion);
            _ = _settingsService.SaveAsync();
        }
    }

    public Task<bool> CreateProfileAsync(string name, App app, bool copyCurrent = false)
    {
        var profile = new DesktopProfile
        {
            Name = string.IsNullOrWhiteSpace(name) ? $"Profile {Profiles.Count + 1}" : name.Trim(),
            SchemaVersion = DesktopProfile.CurrentSchemaVersion,
            WallpaperSettings = new()
        };
        return ApplyProfileAsync(profile.Id, app.WallpaperService, app.LibraryService, app.WidgetService,
            playbackService: app.PlaybackService, playlistService: app.PlaylistService,
            ambientDimService: app.AmbientDimService, newProfile: profile, copyCurrent: copyCurrent);
    }

    public async Task<bool> SaveActiveProfileAsync(string profileId)
    {
        var profile = Settings.Profiles?.FirstOrDefault(p => p.Id == profileId);
        if (profile == null || profileId != ActiveProfileId) return false;

        CaptureProfileFromCurrentSetup(profile);
        await _settingsService.SaveAsync();
        ProfilesChanged?.Invoke(this, EventArgs.Empty);
        Log.Information("Updated desktop profile: {Name} ({Id})", profile.Name, profile.Id);
        return true;
    }

    public async Task<bool> RenameProfileAsync(string profileId, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName)) return false;

        var profile = Settings.Profiles?.FirstOrDefault(p => p.Id == profileId);
        if (profile == null) return false;

        profile.Name = newName.Trim();
        profile.UpdatedAt = DateTimeOffset.UtcNow;

        await _settingsService.SaveAsync();
        ProfilesChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public async Task<bool> DeleteProfileAsync(string profileId)
    {
        if (Settings.Profiles == null || Settings.Profiles.Count <= 1)
        {
            // Always keep at least 1 profile
            return false;
        }

        var profile = Settings.Profiles.FirstOrDefault(p => p.Id == profileId);
        if (profile == null) return false;

        Settings.Profiles.Remove(profile);
        if (Settings.ActiveProfileId == profileId)
        {
            // The caller applies the next profile after deletion. Leave no active ID during
            // this short gap so SaveInternalAsync cannot copy the outgoing live scene into it.
            Settings.ActiveProfileId = null;
        }

        await _settingsService.SaveAsync();
        ProfilesChanged?.Invoke(this, EventArgs.Empty);
        Log.Information("Deleted desktop profile: {Name} ({Id})", profile.Name, profile.Id);
        return true;
    }

    public async Task<bool> ApplyProfileAsync(
        string profileId,
        WallpaperService wallpaperService,
        LibraryService libraryService,
        WidgetService widgetService,
        Action<string>? onNotice = null,
        PlaybackService? playbackService = null,
        PlaylistService? playlistService = null,
        AmbientDimService? ambientDimService = null,
        DesktopProfile? newProfile = null, bool copyCurrent = false)
    {
        await _applyLock.WaitAsync();
        try
        {
            var profile = newProfile ?? Profiles.FirstOrDefault(p => p.Id == profileId);
            if (profile == null) return false;

            Log.Information("Applying desktop profile: {Name} ({Id})", profile.Name, profile.Id);

            using (_settingsService.DeferSavesForProfileTransition())
            {
                // Closing the outgoing frames flushes pending note edits and positions.
                playlistService?.ResetForProfileChange();
                widgetService.CloseForProfileChange();
                if (Profiles.FirstOrDefault(p => p.Id == ActiveProfileId) is { } outgoing)
                    CaptureProfileFromCurrentSetup(outgoing);

                if (newProfile != null)
                {
                    if (copyCurrent) CaptureProfileFromCurrentSetup(profile);
                    Settings.Profiles.Add(profile);
                }

                Settings.Widgets.CopyFrom(profile.Widgets);
                RestoreWallpaperSettings(DesktopProfile.CloneWallpaperSettings(profile.WallpaperSettings));
                Settings.ActiveProfileId = profile.Id;
                if (!copyCurrent)
                {
                    bool missing = await ApplyProfileWallpapersAsync(wallpaperService, libraryService);
                    wallpaperService.ApplyEffectsToAll();
                    wallpaperService.SetPlaybackRate(Settings.Playback.PlaybackRate);
                    wallpaperService.SetVolume(Settings.Audio.Enabled ? Settings.Audio.Volume / 100f : -1f);
                    playbackService?.RefreshAfterProfileChange();
                    ambientDimService?.RefreshAfterProfileChange();
                    if (missing)
                        onNotice?.Invoke($"Some wallpapers in “{profile.Name}” could not be loaded. Those displays will show the Windows background.");
                }

                widgetService.ApplySettings();
                playlistService?.UpdateSettings(triggerChangeOnStartup: false);
                profile.UpdatedAt = DateTimeOffset.UtcNow;
            }

            await _settingsService.SaveAsync();
            ProfilesChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }
        finally
        {
            _applyLock.Release();
        }
    }

    private void RestoreWallpaperSettings(ProfileWallpaperSettings target)
    {
        Settings.Display = target.Display;
        Settings.Playback = target.Playback;
        Settings.Audio = target.Audio;
        Settings.Performance = target.Performance;
        Settings.Effects = target.Effects;
        Settings.AmbientDim = target.AmbientDim;
        Settings.Playlist = target.Playlist;

        Settings.MonitorAssignments = target.MonitorAssignments;
    }

    private static async Task<bool> ApplyProfileWallpapersAsync(
        WallpaperService wallpaperService, LibraryService libraryService)
    {
        // An empty assignment must release the previous player, including a span.
        await wallpaperService.ClearActiveWallpapersAsync();
        bool missing = false;
        foreach (var (deviceId, wallpaperId) in wallpaperService.RestoreTargets().ToArray())
        {
            var wallpaper = ResolveWallpaper(libraryService, wallpaperId);
            if (!IsWallpaperAvailable(wallpaper))
            {
                missing = true;
                continue;
            }
            try
            {
                await wallpaperService.SetWallpaperAsync(deviceId, wallpaper!, skipSave: true);
            }
            catch (Exception ex)
            {
                missing = true;
                Log.Warning(ex, "Could not restore wallpaper on {Monitor}", deviceId);
            }
        }
        return missing;
    }

    private static MorpheX.Core.Models.WallpaperInfo? ResolveWallpaper(LibraryService libraryService, string? wallpaperIdOrPath)
    {
        if (string.IsNullOrWhiteSpace(wallpaperIdOrPath)) return null;
        return libraryService.GetById(wallpaperIdOrPath)
            ?? libraryService.Wallpapers.FirstOrDefault(w =>
                string.Equals(w.EffectivePath, wallpaperIdOrPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(w.SourcePath, wallpaperIdOrPath, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsWallpaperAvailable(MorpheX.Core.Models.WallpaperInfo? wallpaper)
    {
        if (wallpaper == null) return false;
        return wallpaper.Type == WallpaperType.Scene
            ? Directory.Exists(wallpaper.EffectivePath) || File.Exists(wallpaper.EffectivePath)
            : File.Exists(wallpaper.EffectivePath);
    }
}
