using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Application = System.Windows.Application;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using Color = System.Windows.Media.Color;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using MorpheX.Core.Models;
using MorpheX.Core.Services;
using Serilog;

namespace MorpheX;

public static class MonitorPickerHelper
{
    internal static string PlacementHint => ((App)Application.Current).SettingsService.Settings.Display.PlacementMode switch
    {
        "Span" => "Span across displays",
        "Duplicate" => "Mirror on all displays",
        _ => "Per display"
    };

    public static async Task ApplyWallpaperWithPickerAsync(WallpaperInfo wallpaper, Action? onComplete = null)
    {
        var app = (App)Application.Current;
        var monitors = app.MonitorService.Monitors;

        if (monitors.Count == 0)
        {
            Log.Warning("No monitors found, refreshing display list");
            app.MonitorService.Refresh();
            monitors = app.MonitorService.Monitors;
        }

        if (monitors.Count == 0)
        {
            Log.Error("Cannot apply wallpaper: No monitors available");
            return;
        }

        var placement = app.SettingsService.Settings.Display.PlacementMode;
        if (string.Equals(placement, "Span", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(placement, "Duplicate", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                await app.WallpaperService.SetWallpaperOnAllMonitorsAsync(wallpaper);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Could not apply wallpaper to all displays");
                Views.ModernDialogWindow.Error("Displays", "Could not apply wallpaper", ex.Message);
                return;
            }
            onComplete?.Invoke();
            return;
        }

        if (monitors.Count == 1)
        {
            await ApplyToMonitorAsync(monitors[0].DeviceId, wallpaper);
            onComplete?.Invoke();
            return;
        }

        ShowMonitorPicker(monitors, wallpaper, onComplete);
    }

    public static async Task ApplyToMonitorAsync(string monitorDeviceId, WallpaperInfo wallpaper)
    {
        var app = (App)Application.Current;
        try
        {
            await app.WallpaperService.SetWallpaperAsync(monitorDeviceId, wallpaper);
            Log.Information("Applied wallpaper '{Name}' on monitor {DeviceId}",
                wallpaper.Name, monitorDeviceId);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to apply wallpaper '{Name}' on monitor {DeviceId}",
                wallpaper.Name, monitorDeviceId);
            MorpheX.Views.ModernDialogWindow.Error(
                title:   "Wallpaper Error",
                heading: $"Could not apply \u201c{wallpaper.Name}\u201d",
                message: ex.Message);
        }
    }

    private static System.Windows.Media.Brush ThemeBrush(string key) =>
        Application.Current.TryFindResource(key) as System.Windows.Media.Brush ?? System.Windows.SystemColors.WindowBrush;

    private static void ShowMonitorPicker(IReadOnlyList<MonitorInfo> monitors,
                                          WallpaperInfo wallpaper,
                                          Action? onComplete)
    {
        var mainWindow = Application.Current.MainWindow;

        var dialog = new Window
        {
            Title = "Choose a display",
            Width = 400,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = mainWindow,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent
        };

        var outerBorder = new Border
        {
            Background = ThemeBrush("MxStatusBarBrush"),
            CornerRadius = new CornerRadius(12),
            BorderBrush = ThemeBrush("DividerStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(24),
            Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 20,
                ShadowDepth = 4,
                Opacity = 0.5,
                Color = Colors.Black
            }
        };

        var mainStack = new StackPanel();

        var titleText = new TextBlock
        {
            Text = "Choose a display",
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = ThemeBrush("TextFillColorPrimaryBrush"),
            Margin = new Thickness(0, 0, 0, 4)
        };
        mainStack.Children.Add(titleText);

        var subtitleText = new TextBlock
        {
            Text = $"\"{wallpaper.Name}\"",
            FontSize = 13,
            Foreground = ThemeBrush("TextFillColorSecondaryBrush"),
            Margin = new Thickness(0, 0, 0, 16),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        mainStack.Children.Add(subtitleText);

        foreach (var monitor in monitors)
        {
            var btn = CreateMonitorButton(
                monitor.DisplayName,
                $"{monitor.Bounds.Width}×{monitor.Bounds.Height} @ {monitor.RefreshRate}Hz" +
                    (monitor.IsPrimary ? "  •  Primary" : ""),
                monitor.IsPrimary ? Color.FromRgb(0, 120, 212) : Color.FromRgb(60, 60, 60));

            var capturedMonitor = monitor;
            btn.Click += async (_, _) =>
            {
                dialog.Close();
                await ApplyToMonitorAsync(capturedMonitor.DeviceId, wallpaper);
                onComplete?.Invoke();
            };

            mainStack.Children.Add(btn);
        }

        var sep = new Border
        {
            Height = 1,
            Background = ThemeBrush("DividerStrokeColorDefaultBrush"),
            Margin = new Thickness(0, 8, 0, 8)
        };
        mainStack.Children.Add(sep);

        var allBtn = CreateMonitorButton(
            "All displays",
            $"Apply to all {monitors.Count} displays",
            Color.FromRgb(16, 124, 65));

        allBtn.Click += async (_, _) =>
        {
            dialog.Close();
            var app = (App)Application.Current;
            try
            {
                await app.WallpaperService.SetWallpaperOnAllMonitorsAsync(wallpaper);
                Log.Information("Applied wallpaper '{Name}' on all monitors", wallpaper.Name);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to apply wallpaper '{Name}' on all monitors", wallpaper.Name);
            }
            onComplete?.Invoke();
        };
        mainStack.Children.Add(allBtn);

        var cancelBtn = new Button
        {
            Content = "Cancel",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0, 12, 0, 0),
            Padding = new Thickness(0, 8, 0, 8),
            Background = ThemeBrush("CardBackgroundFillColorDefaultBrush"),
            Foreground = ThemeBrush("TextFillColorSecondaryBrush"),
            BorderBrush = ThemeBrush("DividerStrokeColorDefaultBrush"),
            Cursor = System.Windows.Input.Cursors.Hand
        };
        cancelBtn.Click += (_, _) => dialog.Close();
        mainStack.Children.Add(cancelBtn);

        outerBorder.Child = mainStack;
        dialog.Content = outerBorder;

        dialog.PreviewKeyDown += (_, args) =>
        {
            if (args.Key == System.Windows.Input.Key.Escape)
                dialog.Close();
        };

        dialog.ShowDialog();
    }

    private static Button CreateMonitorButton(string title, string subtitle, Color accentColor)
    {
        var btn = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 0, 0, 6),
            Padding = new Thickness(12, 10, 12, 10),
            Background = ThemeBrush("CardBackgroundFillColorDefaultBrush"),
            Foreground = ThemeBrush("TextFillColorPrimaryBrush"),
            BorderBrush = ThemeBrush("DividerStrokeColorDefaultBrush"),
            Cursor = System.Windows.Input.Cursors.Hand
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var iconBorder = new Border
        {
            Width = 32,
            Height = 32,
            CornerRadius = new CornerRadius(16),
            Background = new SolidColorBrush(accentColor),
            VerticalAlignment = VerticalAlignment.Center
        };
        var iconText = new TextBlock
        {
            Text = "🖥",
            FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Brushes.White
        };
        iconBorder.Child = iconText;
        Grid.SetColumn(iconBorder, 0);
        grid.Children.Add(iconBorder);

        var textStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };
        textStack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 14,
            FontWeight = FontWeights.Medium,
            Foreground = ThemeBrush("TextFillColorPrimaryBrush")
        });
        textStack.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontSize = 11,
            Foreground = ThemeBrush("TextFillColorSecondaryBrush"),
            Margin = new Thickness(0, 2, 0, 0)
        });
        Grid.SetColumn(textStack, 1);
        grid.Children.Add(textStack);

        btn.Content = grid;

        btn.MouseEnter += (_, _) =>
            btn.Background = ThemeBrush("MxAccentSubtleBrush");
        btn.MouseLeave += (_, _) =>
            btn.Background = ThemeBrush("CardBackgroundFillColorDefaultBrush");

        return btn;
    }
}
