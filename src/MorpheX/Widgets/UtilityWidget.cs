using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MorpheX.Core.Configuration;
using MorpheX.Services;
using Application = System.Windows.Application;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Panel = System.Windows.Controls.Panel;
using Image = System.Windows.Controls.Image;
using Brushes = System.Windows.Media.Brushes;
using Orientation = System.Windows.Controls.Orientation;

namespace MorpheX.Widgets;

internal sealed class UtilityWidget : Window
{
    private readonly WidgetKind _kind;
    private readonly WidgetSettings _settings;
    private WidgetDesign StyleData => _settings.Design(_kind);
    private readonly DispatcherTimer _timer = new();
    private readonly StackPanel _body = new();
    private readonly TextBlock _value = new() { FontSize = 29, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _caption = new() { FontSize = 13, Opacity = .78, Margin = new Thickness(0, 0, 0, 5) };
    private readonly Border _card = new() { Margin = new Thickness(8), MinWidth = 190, MaxWidth = 360 };
    private readonly Image _photo = new() { Width = 272, Height = 170, Stretch = Stretch.UniformToFill };
    private readonly Border _level = new() { Height = 5, HorizontalAlignment = System.Windows.HorizontalAlignment.Left, CornerRadius = new CornerRadius(2.5) };
    private readonly Border _gauge = new() { Width = 154, Height = 5, Margin = new Thickness(0, 7, 0, 3), CornerRadius = new CornerRadius(2.5) };
    private int _index;
    private long _lastIn, _lastOut;
    private readonly Stopwatch _elapsed = new();

    private readonly bool _preview;
    private string? _previewPhoto;
    internal ImageSource? ExamplePhoto { get; set; }

    public UtilityWidget(WidgetKind kind, WidgetSettings settings, bool preview = false)
    {
        (_kind, _settings) = (kind, settings);
        _preview = preview;
        _gauge.Child = _level;
        _card.Child = _body;
        Content = _card;
        if (preview) return;
        Title = "MorpheX " + kind;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = WidgetWindowHelper.MicroAlphaBrush;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        ShowInTaskbar = ShowActivated = false;
        (Left, Top) = settings.Position(kind);
        ContextMenu = new ContextMenu();
        LocationChanged += (_, _) =>
        {
            settings.Move(kind, Left, Top);
            WidgetWindowHelper.ScheduleWidgetPositionSave(this);
        };
        _timer.Tick += (_, _) => Tick();
        Closed += (_, _) => { _timer.Stop(); _photo.Source = null; };
        Refresh();
    }

    private static void Save()
    {
        if (Application.Current is App app) _ = app.SettingsService.SaveAsync();
    }

    private void ActionButton(Panel parent, string text, Action action)
    {
        var button = new Button
        {
            Content = text,
            Margin = new Thickness(0, 8, 6, 0),
            Padding = new Thickness(10, 4, 10, 4),
            MinHeight = 28,
            FontSize = 12
        };
        if (!_preview) button.Click += (_, _) => action();
        parent.Children.Add(button);
    }

    public void Refresh()
    {
        var d = StyleData;
        bool light = WidgetStyles.LightCard(_settings, _kind);
        WidgetStyles.ApplyCard(_card, _settings, _kind, new Thickness(18, 14, 18, 14));
        Foreground = WidgetStyles.GetWidgetForeground(light);
        _caption.Foreground = Foreground;
        _value.Foreground = WidgetFonts.Ink(d, Foreground);
        _value.FontFamily = WidgetFonts.Face(d.Font, new System.Windows.Media.FontFamily("Segoe UI"));
        _timer.Stop();
        _body.Children.Clear();
        _body.Children.Add(_caption);
        _body.Children.Add(_value);
        bool minimal = d.StyleIndex == 2 && _kind is WidgetKind.Focus or WidgetKind.Battery or WidgetKind.Network;
        _caption.Visibility = minimal || _kind == WidgetKind.Tasks && d.StyleIndex == 1 ? Visibility.Collapsed : Visibility.Visible;
        _value.FontSize = minimal ? 24 : 29;
        if (d.StyleIndex == 1 && _kind is WidgetKind.Focus or WidgetKind.Battery)
        {
            _gauge.Background = WidgetStyles.GetWidgetForeground(light, .16);
            _level.Background = _value.Foreground;
            _body.Children.Add(_gauge);
        }
        _caption.Text = d.Title.Length > 0 ? d.Title : _kind.ToString();
        _value.Text = "";
        _value.Visibility = Visibility.Visible;
        switch (_kind)
        {
            case WidgetKind.Focus:
                if (d.Break) _caption.Text = "Break";
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                _body.Children.Add(row);
                ActionButton(row, d.Target == null ? d.PausedSeconds > 0 ? "Resume" : "Start" : "Pause", () =>
                {
                    if (d.Target is { } end)
                    {
                        d.PausedSeconds = Math.Max(1, (int)Math.Ceiling((end - DateTimeOffset.Now).TotalSeconds));
                        d.Target = null;
                    }
                    else d.Target = DateTimeOffset.Now.AddSeconds(Remaining);
                    Refresh();
                    Save();
                });
                ActionButton(row, "Reset", () => { d.PausedSeconds = 0; d.Target = null; d.Break = false; Refresh(); Save(); });
                if (d.Target != null) Schedule(1);
                break;
            case WidgetKind.Countdown:
                if (d.Target > DateTimeOffset.Now) Schedule(1);
                break;
            case WidgetKind.Tasks:
            case WidgetKind.Launcher:
                _value.Visibility = Visibility.Collapsed;
                string[] entries = d.Items.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (_preview && entries.Length == 0)
                    entries = _kind == WidgetKind.Tasks ? ["[x] Plan the day", "Read", "Take a walk"] : ["Files", "Music", "Photos"];
                if (entries.Length == 0) _body.Children.Add(new TextBlock { Text = "Set up in Widgets", Foreground = Foreground });
                Panel entriesPanel = d.StyleIndex == 2 ? new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }
                    : _kind == WidgetKind.Launcher && d.StyleIndex == 1 ? new WrapPanel() : _body;
                if (entriesPanel != _body) _body.Children.Add(entriesPanel);
                for (int i = 0; i < entries.Length; i++)
                {
                    int index = i;
                    string entry = entries[i];
                    if (_kind == WidgetKind.Launcher)
                    {
                        ActionButton(entriesPanel, Path.GetFileNameWithoutExtension(entry), () => Launch(entry));
                        continue;
                    }
                    bool done = entry.StartsWith("[x] ");
                    string label = done ? entry[4..] : entry;
                    var item = new CheckBox { Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, MaxWidth = 255, Foreground = Foreground }, IsChecked = done };
                    if (!_preview) item.Click += (_, _) =>
                    {
                        entries[index] = (item.IsChecked == true ? "[x] " : "") + label;
                        d.Items = string.Join("\n", entries);
                        Save();
                    };
                    if (d.StyleIndex == 1) { item.MinHeight = 21; item.Padding = new Thickness(3, 0, 3, 0); }
                    entriesPanel.Children.Add(item);
                }
                break;
            case WidgetKind.Battery: Schedule(60); break;
            case WidgetKind.Network: Schedule(2); break;
            case WidgetKind.Photos:
                _value.Visibility = Visibility.Collapsed;
                _photo.Width = d.StyleIndex switch { 1 => 220, 2 => 180, _ => 272 };
                _photo.Height = d.StyleIndex switch { 1 => 220, 2 => 270, _ => 170 };
                _photo.Stretch = d.StyleIndex == 3 ? Stretch.Uniform : Stretch.UniformToFill;
                _body.Children.Add(_photo);
                _index = 0;
                Schedule(Math.Clamp(d.PhotoSeconds, 10, 3600));
                break;
        }
        Tick();
    }

    private void Launch(string path)
    {
        // Only a direct click may open a local program. Never interpret arguments or shell commands.
        try
        {
            if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") ||
                !string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
                throw new FileNotFoundException();
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! });
        }
        catch { _caption.Text = "Could not open app"; }
    }

    private void Schedule(int seconds)
    {
        if (_preview) return;
        _timer.Interval = TimeSpan.FromSeconds(seconds);
        _timer.Start();
    }

    private int Remaining => StyleData.Target is { } end ? (int)Math.Ceiling((end - DateTimeOffset.Now).TotalSeconds)
        : StyleData.PausedSeconds > 0 ? StyleData.PausedSeconds : (StyleData.Break ? 5 : Math.Clamp(StyleData.Minutes, 1, 180)) * 60;

    private void Tick()
    {
        var d = StyleData;
        switch (_kind)
        {
            case WidgetKind.Focus:
                int seconds = Remaining;
                if (_preview) seconds = Math.Max(0, seconds);
                else if (seconds <= 0)
                {
                    d.Break = !d.Break;
                    d.Target = null;
                    d.PausedSeconds = 0;
                    Refresh();
                    Save();
                    return;
                }
                _value.Text = $"{seconds / 60:00}:{seconds % 60:00}";
                _level.Width = 154 * Math.Clamp(seconds / (d.Break ? 300d : Math.Max(60, d.Minutes * 60)), 0, 1);
                break;
            case WidgetKind.Countdown:
                if (d.Target == null && !_preview) { _value.Text = "Pick a date"; break; }
                var target = d.Target ?? DateTimeOffset.Now.AddDays(3).AddHours(4).AddMinutes(16);
                var left = target - DateTimeOffset.Now;
                if (left <= TimeSpan.Zero) { _timer.Stop(); _value.Text = "Today’s the day"; break; }
                _value.Text = d.StyleIndex switch
                {
                    1 => $"{left.Days}d\n{left:hh\\:mm\\:ss}",
                    2 => $"{(int)Math.Ceiling(left.TotalDays)}d",
                    _ => $"{left.Days}d  {left:hh\\:mm\\:ss}"
                };
                break;
            case WidgetKind.Battery:
                if (_preview)
                {
                    _level.Width = 154 * .76;
                    _value.Text = "76%";
                    break;
                }
                var power = System.Windows.Forms.SystemInformation.PowerStatus;
                _gauge.Visibility = power.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) ? Visibility.Collapsed : Visibility.Visible;
                _level.Width = 154 * Math.Clamp(power.BatteryLifePercent, 0, 1);
                _value.Text = power.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)
                    ? "AC power" : $"{power.BatteryLifePercent:P0}  {(power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? "AC" : "")}";
                break;
            case WidgetKind.Network:
                if (_preview)
                {
                    _value.FontSize = d.StyleIndex == 2 ? 15 : 18;
                    _value.Text = d.StyleIndex == 1 ? "↓ 420 KB/s\n↑ 38 KB/s" : "↓ 420   ↑ 38 KB/s";
                    break;
                }
                try
                {
                    long rx = 0, tx = 0;
                    foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                        var stats = adapter.GetIPStatistics();
                        rx += stats.BytesReceived;
                        tx += stats.BytesSent;
                    }
                    double divisor = _elapsed.Elapsed.TotalSeconds * 1024;
                    _value.FontSize = d.StyleIndex == 2 ? 15 : 18;
                    _value.Text = divisor > 0 ? $"↓ {Math.Max(0, (rx - _lastIn) / divisor):N0}   ↑ {Math.Max(0, (tx - _lastOut) / divisor):N0} KB/s" : "Measuring…";
                    if (d.StyleIndex == 1) _value.Text = _value.Text.Replace("   ↑", " KB/s\n↑");
                    (_lastIn, _lastOut) = (rx, tx);
                    _elapsed.Restart();
                }
                catch (NetworkInformationException) { _value.Text = "Offline"; }
                break;
            case WidgetKind.Photos:
                var files = d.Items.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (_preview)
                {
                    if (files.Length == 0 && ExamplePhoto != null)
                    {
                        _previewPhoto = null;
                        _photo.Source = ExamplePhoto;
                        _photo.Visibility = Visibility.Visible;
                        break;
                    }
                    if (files.Length > 0 && files[0] == _previewPhoto && _photo.Source != null) break;
                    _previewPhoto = files.FirstOrDefault();
                }
                _photo.Source = null;
                _photo.Visibility = Visibility.Collapsed;
                _value.Visibility = Visibility.Visible;
                if (files.Length == 0) { _timer.Stop(); _value.Text = "Choose photos"; break; }
                try
                {
                    var path = files[_index++ % files.Length];
                    if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") || !File.Exists(path)) throw new IOException();
                    using var stream = File.OpenRead(path);
                    var image = new BitmapImage();
                    image.BeginInit();
                    image.StreamSource = stream;
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.DecodePixelWidth = 640;
                    image.EndInit();
                    image.Freeze();
                    _photo.Source = image;
                    _photo.Visibility = Visibility.Visible;
                    _value.Visibility = Visibility.Collapsed;
                    _value.Text = "";
                }
                catch { _value.Text = "Photo unavailable"; }
                if (files.Length == 1) _timer.Stop();
                break;
        }
    }
}
