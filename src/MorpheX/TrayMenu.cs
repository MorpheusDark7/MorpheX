using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using MorpheX.Views;
using Serilog;

namespace MorpheX;

internal sealed class TrayMenu : ContextMenuStrip
{
    private readonly App _app;
    private readonly TrayRenderer _renderer = new();
    private readonly Font _heading;
    private bool _busy;

    internal TrayMenu(App app)
    {
        _app = app;
        _heading = new Font(Font, FontStyle.Bold);
        Renderer = _renderer;
        ShowImageMargin = true;
        ShowCheckMargin = false;
    }

    protected override void OnOpening(CancelEventArgs e)
    {
        Populate();
        // NotifyIcon can open a previously empty strip with Cancel preset.
        e.Cancel = false;
        base.OnOpening(e);
    }

    internal void Populate()
    {
        SuspendLayout();
        try
        {
            while (Items.Count > 0)
            {
                var item = Items[0];
                Items.RemoveAt(0);
                item.Dispose();
            }
            _app.RefreshTrayTooltip();
            var version = typeof(App).Assembly.GetName().Version?.ToString(3);
            var header = Add(Items, "Header", $"MorpheX Live   v{version}", "\uE7F4");
            header.Padding = new Padding(4, 10, 26, 10);
            header.Enabled = false;
            header.Font = _heading;
            Add(Items, "Open", "Open MorpheX", "\uE8A7", _app.ShowMainWindow);
            Items.Add(new ToolStripSeparator());

            var playback = _app.PlaybackService;
            Add(Items, "Pause", playback.IsManuallyPaused ? "Resume wallpapers" : "Pause wallpapers",
                playback.IsManuallyPaused ? "\uE768" : "\uE769", () =>
                {
                    if (playback.IsManuallyPaused) playback.Resume();
                    else playback.Pause();
                });
            var audio = _app.SettingsService.Settings.Audio;
            var mute = Add(Items, "Audio", audio.Enabled ? "Mute wallpaper audio" : "Enable wallpaper audio",
                audio.Enabled ? "\uE74F" : "\uE767");
            Run(mute, () => _app.WallpaperService.SetAudioEnabledAsync(!_app.SettingsService.Settings.Audio.Enabled));
            var next = Add(Items, "Next", "Next wallpaper", "\uE893");
            next.Enabled = _app.LibraryService.Wallpapers.Count > 0;
            Run(next, _app.PlaylistService.TriggerNextWallpaperAsync);
            Add(Items, "Displays", "Displays", "\uE7F4", () => _app.OpenPage(typeof(DisplaysPage)));
            Items.Add(new ToolStripSeparator());

            var profiles = _app.ProfileService;
            var active = profiles.ActiveProfileId;
            var submenu = Add(Items, "Profiles", "Desktop profiles", "\uE8B7");
            submenu.DropDown.Renderer = _renderer;
            foreach (var p in profiles.Profiles)
            {
                var item = Add(submenu.DropDownItems, p.Id, p.Name.Replace("&", "&&"), p.Id == active ? "\uE73E" : "");
                item.AccessibleDescription = p.Id == active ? "Active profile" : "Switch profile";
                Run(item, () => _app.SwitchProfileAsync(p.Id));
            }
            submenu.DropDownItems.Add(new ToolStripSeparator());
            Add(submenu.DropDownItems, "Manage", "Manage profiles", "\uE713", () => _app.OpenPage(typeof(ProfilesPage)));
            var save = Add(Items, "Save", "Save active profile", "\uE74E");
            save.Enabled = active != null;
            Run(save, async () =>
            {
                if (active != null && await profiles.SaveActiveProfileAsync(active))
                    ModernDialogWindow.Success("Desktop profiles", "Profile saved", "Your wallpapers, widgets and desktop settings have been saved.");
            });
            var widgets = _app.WidgetService;
            Add(Items, "Widgets", "Widgets", "\uECA5", () => _app.OpenPage(typeof(WidgetsPage)));
            if (widgets != null && (widgets.Hidden || widgets.Frames.Count > 0))
            {
                if (!widgets.Hidden)
                    Add(Items, "Edit", widgets.Editing ? "Finish editing widgets" : "Edit desktop", "\uE70F",
                        () => widgets.SetEditing(!widgets.Editing));
                Add(Items, "Visibility", widgets.Hidden ? "Show widgets" : "Hide widgets", "\uE7B3", widgets.ToggleAllWidgets);
            }
            Items.Add(new ToolStripSeparator());
            Add(Items, "Settings", "Settings", "\uE713", _app.ShowSettings);
            Add(Items, "Exit", "Exit MorpheX", "\uE7E8", _app.ExitApplication);
        }
        finally { ResumeLayout(true); }
    }

    private ToolStripMenuItem Add(ToolStripItemCollection items, string name, string label, string glyph, Action? action = null)
    {
        int pad = (int)Math.Round(7 * DeviceDpi / 96d);
        var item = new ToolStripMenuItem(label) { Name = name, Tag = glyph, Padding = new Padding(4, pad, 10, pad) };
        if (action != null) Run(item, () => { action(); return Task.CompletedTask; });
        items.Add(item);
        return item;
    }

    private void Run(ToolStripMenuItem item, Func<Task> action)
    {
        item.Click += async (_, _) =>
        {
            if (_busy) return;
            _busy = true;
            try { await action(); }
            catch (Exception ex)
            {
                Log.Error(ex, "Tray action failed");
                ModernDialogWindow.Error("MorpheX Live", "Action failed", "Please try again or check Diagnostics.");
            }
            finally { _busy = false; }
        };
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        _heading?.Dispose();
        _renderer?.Dispose();
    }
}
