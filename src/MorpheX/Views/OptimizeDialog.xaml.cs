using System.ComponentModel;
using System.Windows;
using MorpheX.Core.Models;
using MorpheX.Core.Services;
using Serilog;

namespace MorpheX.Views;

internal partial class OptimizeDialog : DialogWindow
{
    private readonly WallpaperInfo _source;
    private CancellationTokenSource? _running;

    public OptimizeDialog(WallpaperInfo source, VideoSize size, bool importing)
    {
        InitializeComponent();
        _source = source;
        SourceInfo.Text = $"{source.Name}  ·  {size}";
        Sizes.ItemsSource = new[] { size.Limit(1080), size.Limit(720) }
            .Where(option => option != size).Distinct().ToArray();
        Sizes.SelectedIndex = 0;
        if (importing) Cancel.Content = "Keep original only";
        Loaded += (_, _) => Cancel.Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_running != null)
        {
            e.Cancel = true;
            _running.Cancel();
            Status.Text = "Canceling…";
        }
        base.OnClosing(e);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        if (_running != null || Sizes.SelectedItem is not VideoSize target) return;
        using var cancellation = _running = new CancellationTokenSource();
        Create.IsEnabled = Sizes.IsEnabled = false;
        Cancel.Content = "Cancel";
        Status.Text = "Creating a copy in your library…";
        Progress.Value = 0;
        Progress.Visibility = Status.Visibility = Visibility.Visible;
        bool success = false;
        try
        {
            var app = (App)System.Windows.Application.Current;
            await app.LibraryService.OptimizeAsync(_source, target,
                new Progress<double>(p => Progress.Value = p), cancellation.Token);
            success = true;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not create optimized wallpaper");
            Progress.Visibility = Visibility.Collapsed;
            Status.Text = "Couldn’t create a copy. Check free space or try another video. Your original is unchanged.";
            Create.IsEnabled = Sizes.IsEnabled = true;
            return;
        }
        finally { _running = null; }
        if (IsVisible) DialogResult = success;
    }
}
