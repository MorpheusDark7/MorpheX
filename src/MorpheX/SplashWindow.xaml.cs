using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace MorpheX;

public partial class SplashWindow : Window
{
    private readonly bool _animate = SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;

    public SplashWindow()
    {
        InitializeComponent();
        if (SystemParameters.HighContrast) return;

        // Decode a small bundled still. Startup must also work without the sample files.
        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "DefaultWallpapers", "violet-hour.jpg");
        if (!File.Exists(path)) return;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = 960;
            image.UriSource = new Uri(path);
            image.EndInit();
            var landscape = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
            landscape.Freeze();
            Landscape.Background = landscape;
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException)
        {
            Serilog.Log.Debug(ex, "Startup artwork unavailable");
        }
    }

    public void Report(string status, double fraction)
    {
        StatusText.Text = status;
        double start = ProgressScale.ScaleX;
        double end = Math.Clamp(fraction, 0, 1);
        ProgressScale.ScaleX = end;
        if (!_animate || !IsLoaded) return;
        ProgressScale.BeginAnimation(ScaleTransform.ScaleXProperty,
            new DoubleAnimation(start, end, TimeSpan.FromMilliseconds(140))
            {
                FillBehavior = FillBehavior.Stop,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            });
    }
}
