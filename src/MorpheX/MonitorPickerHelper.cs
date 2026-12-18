using System.Windows;
using System.Windows.Controls;
using Application = System.Windows.Application;
using HorizontalAlignment = System.Windows.HorizontalAlignment;
using MorpheX.Core.Models;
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

        BuildMonitorPicker(monitors, wallpaper, onComplete).ShowDialog();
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

    internal static Views.DialogWindow BuildMonitorPicker(IReadOnlyList<MonitorInfo> monitors,
        WallpaperInfo wallpaper, Action? onComplete = null)
    {
        var panel = new StackPanel();
        var dialog = new Views.DialogWindow
        {
            Title = "Choose a display", Tag = Wpf.Ui.Controls.SymbolRegular.Desktop24,
            Owner = Application.Current.MainWindow, Content = panel
        };
        var label = new TextBlock
        {
            Text = $"Apply “{wallpaper.Name}” to", TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(22, 0, 22, 10)
        };
        label.SetResourceReference(FrameworkElement.StyleProperty, "DialogBody");
        panel.Children.Add(label);

        Wpf.Ui.Controls.Button Choice(string name, string details)
        {
            var text = new StackPanel();
            text.Children.Add(new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            var subtitle = new TextBlock { Text = details, Margin = new Thickness(0, 3, 0, 0) };
            subtitle.SetResourceReference(FrameworkElement.StyleProperty, "SettingDescriptionStyle");
            text.Children.Add(subtitle);
            var button = new Wpf.Ui.Controls.Button
            {
                Content = text, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(22, 6, 22, 0),
                Padding = new Thickness(15, 11, 15, 11), Icon = new Wpf.Ui.Controls.SymbolIcon(Wpf.Ui.Controls.SymbolRegular.Desktop24)
            };
            System.Windows.Automation.AutomationProperties.SetName(button, name + " " + details);
            panel.Children.Add(button);
            return button;
        }

        foreach (var monitor in monitors)
        {
            var button = Choice(monitor.DisplayName, $"{monitor.Bounds.Width} × {monitor.Bounds.Height}   ·   {monitor.RefreshRate} Hz" +
                (monitor.IsPrimary ? "   ·   Primary" : ""));
            button.Click += async (_, _) =>
            {
                dialog.Close();
                await ApplyToMonitorAsync(monitor.DeviceId, wallpaper);
                onComplete?.Invoke();
            };
        }
        Choice("All displays", $"Apply to all {monitors.Count} displays").Click += async (_, _) =>
        {
            dialog.Close();
            try
            {
                await ((App)Application.Current).WallpaperService.SetWallpaperOnAllMonitorsAsync(wallpaper);
                onComplete?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to apply wallpaper to all displays");
                Views.ModernDialogWindow.Error("Displays", "Could not apply wallpaper", ex.Message);
            }
        };
        var footer = new Border
        {
            Child = new Wpf.Ui.Controls.Button { Content = "Cancel", MinWidth = 92, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right }
        };
        footer.SetResourceReference(FrameworkElement.StyleProperty, "DialogActions");
        panel.Children.Add(footer);
        return dialog;
    }
}
