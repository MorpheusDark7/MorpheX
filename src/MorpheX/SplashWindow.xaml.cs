using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MorpheX;

public partial class SplashWindow : Window
{
    private readonly bool _animate = SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;

    public SplashWindow()
    {
        InitializeComponent();
        if (SystemParameters.HighContrast)
        {
            Waves.Visibility = Visibility.Collapsed;
            Landscape.Background = System.Windows.Media.Brushes.Black;
        }
        if (_animate) Loaded += RevealBrand;
    }

    private void RevealBrand(object sender, RoutedEventArgs e)
    {
        Loaded -= RevealBrand;
        static DoubleAnimation Enter(double start, double end, int ms) =>
            new(start, end, TimeSpan.FromMilliseconds(ms))
            {
                FillBehavior = FillBehavior.Stop,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
        Lift.BeginAnimation(TranslateTransform.YProperty, Enter(10, 0, 340));
        Brand.BeginAnimation(OpacityProperty, Enter(.64, 1, 290));
        Drift.BeginAnimation(TranslateTransform.YProperty, Enter(26, 0, 640));
        Waves.BeginAnimation(OpacityProperty, Enter(.12, 1, 520));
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
