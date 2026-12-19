using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Application = System.Windows.Application;
using System.Windows.Controls;
using Microsoft.Win32;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using FolderBrowserDialog = System.Windows.Forms.FolderBrowserDialog;
using MorpheX.Core.Models;
using MorpheX.Core.Services;
using MorpheX.Views;
using Serilog;

namespace MorpheX;

public partial class LibraryPage : Page
{
    public LibraryPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Application.Current is App app && app.LibraryService != null)
        {
            app.LibraryService.LibraryChanged -= OnLibraryChanged;
            app.LibraryService.LibraryChanged += OnLibraryChanged;
        }
        RefreshWallpaperList();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (Application.Current is App app && app.LibraryService != null)
        {
            app.LibraryService.LibraryChanged -= OnLibraryChanged;
        }
    }

    private readonly SemaphoreSlim _importQueue = new(1, 1);
    private bool _importing;

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        // A folder import raises one event per file. Rebuild the grid once at the end.
        if (Dispatcher.CheckAccess() && _importing) return;
        Dispatcher.InvokeAsync(() =>
        {
            if (IsLoaded) RefreshWallpaperList();
        });
    }

    private List<WallpaperInfo> _allWallpapers = new();

    public void RefreshWallpaperList()
    {
        var app = (App)Application.Current;
        var wallpapers = app.LibraryService.Wallpapers;

        foreach (var w in wallpapers)
        {
            w.IsActive = app.WallpaperService != null && app.WallpaperService.IsWallpaperActive(w.Id);
        }

        _allWallpapers = wallpapers.ToList();
        ApplyFilter();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter();
    }

    private void FilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyFilter();

    private void SortCombo_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyFilter();

    private sealed record WallpaperGroup(string Title, List<WallpaperInfo> Wallpapers, Visibility HeadingVisibility);

    private void ApplyFilter()
    {
        // ComboBox selection events can fire while XAML is still creating this
        // page. Do not access named controls until initialization is complete.
        if (WallpaperGrid == null || WallpaperCountText == null ||
            EmptyState == null || SearchEmptyState == null)
        {
            return;
        }

        var query = SearchBox?.Text?.Trim() ?? string.Empty;
        IEnumerable<WallpaperInfo> filtered = string.IsNullOrEmpty(query)
            ? _allWallpapers
            : _allWallpapers.Where(w =>
                w.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                w.Type.ToString().Contains(query, StringComparison.OrdinalIgnoreCase) ||
                (w.Tags?.Any(tag => tag.Contains(query, StringComparison.OrdinalIgnoreCase)) ?? false));

        var filter = (FilterCombo?.SelectedItem as ComboBoxItem)?.Tag as string ?? "All";
        filtered = filter switch
        {
            "Image" or "Video" when Enum.TryParse<WallpaperType>(filter, out var type) =>
                filtered.Where(w => w.Type == type),
            _ => filtered
        };

        var sort = (SortCombo?.SelectedItem as ComboBoxItem)?.Tag as string ?? "Newest";
        var results = sort switch
        {
            "Name" => filtered.OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            _ => filtered.OrderByDescending(w => w.DateAdded).ToList()
        };

        // Assign each tile once, even when a wallpaper belongs to multiple collections.
        // In a single-group library the page title already supplies the context.
        var library = ((App)Application.Current).LibraryService;
        var groups = new List<WallpaperGroup>();
        var assigned = new HashSet<string>();
        foreach (var collection in library.Collections)
        {
            if (collection.WallpaperIds.Count == 0) continue;
            var ids = collection.WallpaperIds.ToHashSet();
            var matches = results.Where(w => ids.Contains(w.Id) && assigned.Add(w.Id)).ToList();
            if (matches.Count > 0) groups.Add(new(collection.Name, matches, Visibility.Visible));
        }
        var personal = new List<WallpaperInfo>();
        var builtIn = new List<WallpaperInfo>();
        var samples = Path.Combine(AppContext.BaseDirectory, "Assets", "DefaultWallpapers");
        foreach (var wallpaper in results)
        {
            if (assigned.Contains(wallpaper.Id)) continue;
            bool bundled = string.Equals(Path.GetDirectoryName(wallpaper.SourcePath), samples, StringComparison.OrdinalIgnoreCase);
            (bundled ? builtIn : personal).Add(wallpaper);
        }
        if (personal.Count > 0) groups.Add(new("Your wallpapers", personal, Visibility.Visible));
        if (builtIn.Count > 0) groups.Add(new("Built-in wallpapers", builtIn, Visibility.Visible));
        if (groups.Count == 1) groups[0] = groups[0] with { HeadingVisibility = Visibility.Collapsed };
        WallpaperGrid.ItemsSource = groups;

        bool isSearching = !string.IsNullOrEmpty(query) || filter != "All";
        WallpaperCountText.Text = isSearching
            ? $"{results.Count} of {_allWallpapers.Count} wallpaper{(_allWallpapers.Count != 1 ? "s" : "")}"
            : $"{_allWallpapers.Count} wallpaper{(_allWallpapers.Count != 1 ? "s" : "")}";
        WallpaperCountText.Text += "   ·   " + MonitorPickerHelper.PlacementHint;
        EmptyState.Visibility = (!isSearching && _allWallpapers.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
        SearchEmptyState.Visibility = (isSearching && results.Count == 0) ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void AddWallpaperButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Add Wallpaper",
            Filter = LibraryService.GetFileFilter(),
            Multiselect = true
        };

        if (dialog.ShowDialog() == true)
        {
            await ImportFilesAsync(dialog.FileNames);
        }
    }

    private void Grid_DragOver(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
        {
            e.Effects = System.Windows.DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private async void ImportFolderButton_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "Choose a folder to scan for supported wallpapers",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
            !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            await ImportFilesAsync(new[] { dialog.SelectedPath });
        }
    }

    private async void Grid_Drop(object sender, System.Windows.DragEventArgs e)
    {
        if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(System.Windows.DataFormats.FileDrop);
            if (files != null && files.Length > 0)
            {
                await ImportFilesAsync(files);
            }
        }
    }

    private async Task ImportFilesAsync(IEnumerable<string> files)
    {
        // A second drag-and-drop can arrive while an earlier batch is awaiting disk I/O.
        await _importQueue.WaitAsync();
        _importing = true;
        try
        {
            await ImportBatchAsync(files);
        }
        finally
        {
            _importing = false;
            _importQueue.Release();
            if (IsLoaded) RefreshWallpaperList();
        }
    }

    private async Task ImportBatchAsync(IEnumerable<string> files)
    {
        var app = (App)Application.Current;
        var failedFiles = new List<string>();
        var knownIds = app.LibraryService.Wallpapers.Select(w => w.Id).ToHashSet();
        WallpaperInfo? single = null;
        int importedCount = 0;
        int duplicateCount = 0;
        bool hasGifFiles = false;
        bool hasSceneFiles = false;

        foreach (var file in ExpandImportFiles(files, failedFiles))
        {
            var ext = Path.GetExtension(file);

            // 1. Check for unsupported GIF files
            if (ext.Equals(".gif", StringComparison.OrdinalIgnoreCase))
            {
                hasGifFiles = true;
                continue;
            }

            // 2. Check for unsupported Wallpaper Engine / Scene files
            bool isSceneFile = ext.Equals(".pkg", StringComparison.OrdinalIgnoreCase) ||
                               (ext.Equals(".zip", StringComparison.OrdinalIgnoreCase) && LibraryService.IsSceneZip(file)) ||
                               string.Equals(Path.GetFileName(file), "project.json", StringComparison.OrdinalIgnoreCase) ||
                               LibraryService.IsSceneFolder(file);

            if (isSceneFile)
            {
                hasSceneFiles = true;
                continue;
            }

            try
            {
                var added = await app.LibraryService.AddWallpaperAsync(file);
                if (added == null)
                {
                    failedFiles.Add($"{Path.GetFileName(file)} (unsupported format '{ext}')");
                }
                else if (knownIds.Add(added.Id))
                {
                    single = added;
                    importedCount++;
                }
                else
                {
                    duplicateCount++;
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to add wallpaper: {File}", file);
                failedFiles.Add($"{Path.GetFileName(file)} ({ex.Message})");
            }
        }

        if (hasGifFiles)
        {
            ModernDialogWindow.Warning(
                title:   "GIF Not Supported",
                heading: "GIF files are not supported",
                message: "Choose an MP4 or WebM video for an animated wallpaper.");
        }

        if (hasSceneFiles)
        {
            ModernDialogWindow.Warning(
                title:   "File Type Not Supported",
                heading: "Wallpaper Engine files not supported",
                message: "Wallpaper Engine Scene and package files (.pkg, .zip) are not supported.\n\n" +
                         "Please use supported video formats like MP4 or WebM instead.");
        }

        if (failedFiles.Count > 0)
        {
            ModernDialogWindow.Warning(
                title:   "Import Failed",
                heading: $"{failedFiles.Count} file{(failedFiles.Count == 1 ? "" : "s")} could not be added",
                message: "The following file(s) could not be added to the library:\n" +
                         string.Join("\n", failedFiles.Select(f => $"  • {f}")) +
                         "\n\nSupported formats: Video (MP4, WEBM, MKV, MOV, AVI), Images (PNG, JPG, JPEG, BMP, WEBP, TIFF).");
        }

        if (IsLoaded && importedCount == 1 && duplicateCount == 0 && failedFiles.Count == 0 &&
            single is { Type: WallpaperType.Video })
            await OfferOptimizationAsync(single, importing: true);

        if (importedCount > 1 || duplicateCount > 0)
        {
            var summary = $"Added {importedCount} wallpaper{(importedCount == 1 ? string.Empty : "s")} to your library.";
            if (duplicateCount > 0)
                summary += $" {duplicateCount} duplicate{(duplicateCount == 1 ? string.Empty : "s")} were skipped.";
            ModernDialogWindow.Success(
                title:   "Import Complete",
                heading: "Wallpapers imported successfully",
                message: summary);
        }

    }

    private static IEnumerable<string> ExpandImportFiles(IEnumerable<string> entries, List<string> failedFiles)
    {
        foreach (var entry in entries)
        {
            if (Directory.Exists(entry))
            {
                // If entry itself is a WE scene folder, skip it (will be flagged if needed)
                if (LibraryService.IsSceneFolder(entry))
                {
                    yield return entry;
                    continue;
                }

                // Scan directory recursively
                IEnumerable<string> files;
                try
                {
                    files = Directory.EnumerateFiles(entry, "*", new EnumerationOptions
                    {
                        RecurseSubdirectories = true,
                        IgnoreInaccessible = true,
                        ReturnSpecialDirectories = false
                    });
                }
                catch (Exception ex)
                {
                    failedFiles.Add($"{Path.GetFileName(entry)} ({ex.Message})");
                    continue;
                }

                foreach (var file in files)
                {
                    var ext = Path.GetExtension(file);
                    if (ext.Equals(".pkg", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (ext.Equals(".gif", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (LibraryService.IsSupportedExtension(ext))
                    {
                        yield return file;
                    }
                }
                continue;
            }

            // Regular file
            yield return entry;
        }
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RefreshWallpaperList();
    }

    private async void WallpaperCard_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.DataContext is WallpaperInfo wallpaper)
        {
            Log.Information("User clicked wallpaper card: '{Name}' ({Type})", wallpaper.Name, wallpaper.Type);
            await ApplyWallpaperAsync(wallpaper);
        }
    }

    private static WallpaperInfo? GetWallpaperFromMenuItem(object sender)
    {
        if (sender is not MenuItem mi) return null;
        if (mi.Parent is ContextMenu cm && cm.PlacementTarget is FrameworkElement target)
            return target.Tag as WallpaperInfo;
        return mi.DataContext as WallpaperInfo;
    }

    private async void ContextMenu_Apply_Click(object sender, RoutedEventArgs e)
    {
        var wp = GetWallpaperFromMenuItem(sender);
        if (wp != null) await ApplyWallpaperAsync(wp);
    }

    private void ContextMenu_Favorite_Click(object sender, RoutedEventArgs e)
    {
        var wp = GetWallpaperFromMenuItem(sender);
        if (wp == null) return;
        var app = (App)Application.Current;
        app.LibraryService.SetFavorite(wp.Id, !wp.IsFavorite);
        Log.Information("Context menu: toggled favorite for '{Name}'", wp.Name);
        RefreshWallpaperList();
    }

    private void ContextMenu_Info_Click(object sender, RoutedEventArgs e)
    {
        var wp = GetWallpaperFromMenuItem(sender);
        if (wp == null) return;
        var dialog = new WallpaperInfoDialog(wp, RefreshWallpaperList)
        {
            Owner = Window.GetWindow(this)
        };
        dialog.ShowDialog();
    }

    private void ContextMenu_OpenLocation_Click(object sender, RoutedEventArgs e)
    {
        var wp = GetWallpaperFromMenuItem(sender);
        if (wp == null) return;
        var path = wp.EffectivePath;
        if (File.Exists(path))
        {
            Process.Start("explorer.exe", $"/select,\"{path}\"");
        }
        else if (Directory.Exists(path))
        {
            Process.Start("explorer.exe", $"\"{path}\"");
        }
        else
        {
            Log.Warning("Cannot open file location — file not found: {Path}", path);
            ModernDialogWindow.Warning(
                title:   "File Not Found",
                heading: "Wallpaper file missing",
                message: $"The wallpaper file could not be found on disk:\n{path}\n\nIt may have been moved, renamed, or deleted.");
        }
    }

    private async void Optimize_Click(object sender, RoutedEventArgs e)
    {
        if (GetWallpaperFromMenuItem(sender) is { Type: WallpaperType.Video } video)
            await OfferOptimizationAsync(video, importing: false);
    }

    private async Task OfferOptimizationAsync(WallpaperInfo video, bool importing)
    {
        try
        {
            var size = await VideoOptimizer.InspectAsync(video.EffectivePath);
            if (!IsLoaded || (importing && size == size.Limit(1080))) return;
            if (size == size.Limit(720))
            {
                ModernDialogWindow.Information("Optimize video", "This video is already lightweight",
                    "The resolution and frame rate are already within the smaller preset.");
                return;
            }
            var dialog = new OptimizeDialog(video, size, importing) { Owner = Window.GetWindow(this) };
            dialog.ShowDialog();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Video optimization unavailable");
            if (!importing) ModernDialogWindow.Warning("Optimize video", "Windows could not read this video",
                "Try an H.264 MP4 file. The original wallpaper has not changed.");
        }
    }

    private async void ContextMenu_Delete_Click(object sender, RoutedEventArgs e)
    {
        var wp = GetWallpaperFromMenuItem(sender);
        if (wp == null) return;
        bool confirmed = ModernDialogWindow.Confirm(
            title:         "Remove Wallpaper",
            heading:       $"Remove \u201c{wp.Name}\u201d?",
            message:       ((App)Application.Current).LibraryService.IsOptimizedCopy(wp)
                ? "This deletes the optimized copy. Your original file stays on disk."
                : "This will remove the wallpaper from your library. The original file on disk will not be deleted.",
            primaryText:   "Remove",
            secondaryText: "Cancel",
            icon:          ModernDialogIcon.Warning);

        if (confirmed)
        {
            var app = (App)Application.Current;
            await app.LibraryService.RemoveWallpaperAsync(wp.Id);
            Log.Information("Removed wallpaper '{Name}' from library", wp.Name);
            RefreshWallpaperList();
        }
    }

    private async void DeleteAllButton_Click(object sender, RoutedEventArgs e)
    {
        var app = (App)Application.Current;
        if (_allWallpapers.Count == 0)
        {
            ModernDialogWindow.Information(
                title:   "Library Empty",
                heading: "No wallpapers to delete",
                message: "There are currently no wallpapers in your library.");
            return;
        }

        bool confirmed = ModernDialogWindow.Confirm(
            title:         "Delete All Wallpapers",
            heading:       $"Delete all {_allWallpapers.Count} wallpaper{(_allWallpapers.Count == 1 ? "" : "s")}?",
            message:       "This will remove all wallpapers from your MorpheX library.\n\nOptimized copies will be deleted. Your original files stay on disk.",
            primaryText:   "Delete All",
            secondaryText: "Cancel",
            icon:          ModernDialogIcon.Warning);

        if (!confirmed) return;

        await app.LibraryService.ClearAllWallpapersAsync();
        Log.Information("User cleared all wallpapers from library");
        ModernDialogWindow.Success(
            title:   "Library Cleared",
            heading: "All wallpapers removed",
            message: "All wallpapers have been removed from your library.");
        RefreshWallpaperList();
    }

    private async Task ApplyWallpaperAsync(WallpaperInfo wallpaper)
    {
        if (wallpaper.Type == WallpaperType.AnimatedImage)
        {
            ModernDialogWindow.Warning(
                title:   "Not Supported",
                heading: "GIF files are not supported",
                message: "Choose an MP4 or WebM video for an animated wallpaper.");
            return;
        }

        if (wallpaper.Type == WallpaperType.Scene)
        {
            ModernDialogWindow.Warning(
                title:   "Not Supported",
                heading: "Wallpaper Engine files not supported",
                message: "Wallpaper Engine Scene files are not supported. Please use MP4 or WebM videos instead.");
            return;
        }

        if (wallpaper.Type is not (WallpaperType.Image or WallpaperType.Video))
        {
            ModernDialogWindow.Information(
                title:   "Not Supported",
                heading: $"{wallpaper.Type} type not supported",
                message: $"{wallpaper.Type} wallpapers are not supported by the MorpheX playback engine.");
            return;
        }

        await MonitorPickerHelper.ApplyWallpaperWithPickerAsync(wallpaper, RefreshWallpaperList);
    }
}
