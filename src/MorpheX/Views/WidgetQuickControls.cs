using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using MorpheX.Views;
using Screen = System.Windows.Forms.Screen;

namespace MorpheX;

public partial class WidgetsPage
{
    // Translate the preview and toolbar only once they reach the top of the viewport.
    // This keeps a single scroll area and a single set of keyboard focus targets.
    private void EditorScrolled(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource != Scroll || Editor?.IsVisible != true) return;
        if (e.ViewportHeightChange != 0) FitBackdrop();
        double top = Pinned.TranslatePoint(new System.Windows.Point(), Scroll).Y - QuickOffset.Y;
        QuickOffset.Y = Math.Max(0, -top);
        // Clip the scrolled content at the toolbar, including its rounded corners.
        double hidden = Pinned.ActualHeight - EditorSections.TranslatePoint(new System.Windows.Point(), Scroll).Y;
        EditorSections.Clip = hidden > 0
            ? new System.Windows.Media.RectangleGeometry(new Rect(0, hidden, EditorSections.ActualWidth, EditorSections.ActualHeight))
            : null;
    }

    // Leave most of a small window to the options.
    private void FitBackdrop() => Backdrop.Height = Math.Clamp(Math.Round(Scroll.ViewportHeight * .24), 100, 180);

    private void SectionFocused(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e)
    {
        if (e.NewFocus is not FrameworkElement element || QuickOffset.Y <= 0) return;
        double top = element.TranslatePoint(new System.Windows.Point(), Scroll).Y;
        if (top < Pinned.ActualHeight)
            Scroll.ScrollToVerticalOffset(Scroll.VerticalOffset + top - Pinned.ActualHeight - 8);
    }

    private void SyncQuickControls()
    {
        bool locked = Root.WidgetsLocked || Design.Locked;
        bool enabled = Selected.Enabled(_kind);
        bool moving = !locked && Frame is { } frame && Host.WidgetService.IsEditing(frame);
        PositionLock.IsChecked = locked;
        ClickThrough.IsChecked = Design.PassThrough;
        VisibilityButton.Content = enabled ? "Hide widget" : "Add to desktop";
        MoveButton.Content = moving ? "Done" : locked ? "Unlock and move" : "Move and resize";
        MoveButton.ToolTip = locked ? "Unlock only this widget to move and resize it."
            : moving ? "Finish editing the desktop." : "Show resize handles on the desktop.";
        MoveButton.Visibility = CenterButton.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
        MoveButton.IsEnabled = CenterButton.IsEnabled = !Host.WidgetService.Hidden;
        Placement.IsEnabled = !locked;
        PlacementHeader.IsEnabled = !locked;
        PlacementHeader.ToolTip = locked ? "Turn off Lock position to change size or position." : null;
        ToolTipService.SetShowOnDisabled(PlacementHeader, true);
        if (_sizeRow == null) return;
        _sizeRow.IsEnabled = !locked;
        _sizeRow.ToolTip = locked ? "Turn off Lock position to change the size." : null;
        ToolTipService.SetShowOnDisabled(_sizeRow, true);
    }

    private void PositionLock_Click(object sender, RoutedEventArgs e)
    {
        Host.WidgetService.SetLocked(_kind, Selected, PositionLock.IsChecked == true);
        SyncQuickControls();
        QueueSave();
    }

    private void ClickThrough_Click(object sender, RoutedEventArgs e)
    {
        Design.PassThrough = ClickThrough.IsChecked == true;
        Frame?.Sync();
        QueueSave();
    }

    private bool AllowMovement()
    {
        if (!Root.WidgetsLocked && !Design.Locked) return true;
        if (!ModernDialogWindow.Confirm("Widgets", "Unlock this widget?",
            "You can move and resize this widget. Other widgets will keep their locks.",
            "Unlock", "Cancel", owner: Window.GetWindow(this))) return false;
        Host.WidgetService.SetLocked(_kind, Selected, false);
        SyncQuickControls();
        QueueSave();
        return true;
    }

    private void Move_Click(object sender, RoutedEventArgs e)
    {
        if (!Selected.Enabled(_kind) || !AllowMovement()) return;
        if (Frame is not { } frame) return;
        var service = Host.WidgetService;
        service.SetEditing(!service.IsEditing(frame), frame);
        SyncQuickControls();
    }

    private void Center_Click(object sender, RoutedEventArgs e)
    {
        if (!Selected.Enabled(_kind) || !AllowMovement()) return;
        if (Frame is { } frame)
            CenterWidget(Screen.FromHandle(new WindowInteropHelper(frame.Window).Handle));
    }

    private void CenterWidget(Screen screen)
    {
        if (Frame is not { } frame) return;
        frame.CenterOn(screen);
        Selected.Move(_kind, frame.Window.Left, frame.Window.Top);
        QueueSave();
    }
}
