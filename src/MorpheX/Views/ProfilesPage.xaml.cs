using System.Windows;
using System.Windows.Controls;
using MorpheX.Core.Configuration;
using MorpheX.Core.Models;
using MorpheX.Views;
using Application = System.Windows.Application;

namespace MorpheX;

public partial class ProfilesPage : Page
{
    private static App Host => (App)Application.Current;
    private sealed record Row(string Id, string Name, string Summary, bool Active, bool CanDelete, Visibility Changes = Visibility.Collapsed);

    public ProfilesPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            Host.ProfileService.ProfilesChanged += OnProfilesChanged;
            Host.SettingsService.SettingsChanged += OnProfilesChanged;
            RenderProfiles();
        };
        Unloaded += (_, _) =>
        {
            Host.ProfileService.ProfilesChanged -= OnProfilesChanged;
            Host.SettingsService.SettingsChanged -= OnProfilesChanged;
        };
    }

    private bool _queued;
    private void OnProfilesChanged(object? sender, EventArgs e)
    {
        if (_queued) return;
        _queued = true;
        Dispatcher.InvokeAsync(() =>
        {
            _queued = false;
            if (IsLoaded) RenderProfiles();
        });
    }

    private async void Autosave_Click(object sender, RoutedEventArgs e) =>
        await Host.ProfileService.SetAutosaveAsync(Autosave.IsChecked == true);

    public void RenderProfiles()
    {
        var service = Host.ProfileService;
        Autosave.IsChecked = Host.SettingsService.Settings.AutosaveProfiles;
        SaveHint.Text = Autosave.IsChecked == true
            ? "Changes are saved to the active profile automatically."
            : "Use Save changes before switching profiles or quitting. Turning this on saves your current setup.";
        var active = service.Profiles.FirstOrDefault(p => p.Id == service.ActiveProfileId);
        if (active != null)
        {
            var live = new DesktopProfile();
            live.Capture(Host.SettingsService.Settings);
            bool dirty = !Host.SettingsService.Settings.AutosaveProfiles && HasChanges(active, live);
            var row = new Row(active.Id, active.Name, Summary(live, active.UpdatedAt), true,
                service.Profiles.Count > 1, dirty ? Visibility.Visible : Visibility.Collapsed);
            if (!row.Equals(ActiveCard.Content)) ActiveCard.Content = row;
        }
        var others = service.Profiles.Where(p => p != active)
            .Select(p => new Row(p.Id, p.Name, Summary(p, p.UpdatedAt), false, true)).ToList();
        SavedGroup.Visibility = others.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (ProfilesContainer.ItemsSource is not List<Row> previous || !previous.SequenceEqual(others))
            ProfilesContainer.ItemsSource = others;
    }

    // Compare only the fields Save changes captures. Opening a widget editor can
    // create a default design, which is equivalent to an absent design.
    internal static bool HasChanges(DesktopProfile saved, DesktopProfile current)
    {
        static System.Text.Json.Nodes.JsonNode? Snapshot(DesktopProfile profile)
        {
            var widgets = profile.Widgets.Snapshot();
            static void Normalize(WidgetSettings settings)
            {
                foreach (var kind in Enum.GetValues<WidgetKind>()) settings.Design(kind);
                foreach (var copy in settings.Copies) Normalize(copy.Options);
            }
            Normalize(widgets);
            return System.Text.Json.JsonSerializer.SerializeToNode(new { widgets, profile.WallpaperSettings });
        }
        return !System.Text.Json.Nodes.JsonNode.DeepEquals(Snapshot(saved), Snapshot(current));
    }

    private static string Summary(DesktopProfile profile, DateTimeOffset savedAt)
    {
        var widgets = profile.Widgets;
        int count = Enum.GetValues<WidgetKind>().Count(widgets.Enabled) + widgets.Copies.Count(c => c.Options.Enabled(c.Kind));
        string layout = profile.MonitorWallpapers.Count switch
        {
            0 => "Windows background",
            _ when profile.PlacementMode == "Span" => "Spanned wallpaper",
            _ when profile.PlacementMode == "Duplicate" => "Mirrored wallpaper",
            1 => "1 display",
            int n => $"{n} displays"
        };
        return $"{layout}   ·   {count} {(count == 1 ? "widget" : "widgets")}   ·   Updated {savedAt:MMM d, yyyy}";
    }

    private static Row Selected(object sender) => (Row)((FrameworkElement)sender).DataContext;

    private static Task<bool> SwitchAsync(string id) =>
        Host.ProfileService.ApplyProfileAsync(id, Host.WallpaperService, Host.LibraryService, Host.WidgetService,
            notice => ModernDialogWindow.Warning("Desktop profiles", "Wallpaper unavailable", notice),
            Host.PlaybackService, Host.PlaylistService, Host.AmbientDimService);

    private async void Switch_Click(object sender, RoutedEventArgs e) => await SwitchAsync(Selected(sender).Id);

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        var row = Selected(sender);
        if (await Host.ProfileService.SaveActiveProfileAsync(row.Id))
            ModernDialogWindow.Success("Desktop profiles", "Profile saved", $"Your widgets, wallpapers and settings were saved to “{row.Name}”.");
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        var row = Selected(sender);
        if (!ModernDialogWindow.Confirm("Desktop profiles", $"Delete “{row.Name}”?",
            "This removes the profile and its widget data. Wallpapers stay in your library.",
            "Delete", "Cancel", ModernDialogIcon.Warning)) return;

        var service = Host.ProfileService;
        if (service.ActiveProfileId == row.Id)
        {
            var next = service.Profiles.FirstOrDefault(p => p.Id != row.Id);
            if (next == null || !await SwitchAsync(next.Id)) return;
        }
        await service.DeleteProfileAsync(row.Id);
    }

    private async void Rename_Click(object sender, RoutedEventArgs e)
    {
        var row = Selected(sender);
        var dialog = new ProfileNameDialog(row.Name, ProfileAction.Rename) { Owner = Host.MainWindow };
        if (dialog.ShowDialog() == true) await Host.ProfileService.RenameProfileAsync(row.Id, dialog.ProfileName);
    }

    private async void New_Click(object sender, RoutedEventArgs e) => await CreateAsync(ProfileAction.Create);
    private async void Copy_Click(object sender, RoutedEventArgs e) => await CreateAsync(ProfileAction.Copy);

    private static async Task CreateAsync(ProfileAction action)
    {
        var dialog = new ProfileNameDialog($"Profile {Host.ProfileService.Profiles.Count + 1}", action) { Owner = Host.MainWindow };
        if (dialog.ShowDialog() == true)
            await Host.ProfileService.CreateProfileAsync(dialog.ProfileName, Host, action == ProfileAction.Copy);
    }
}
