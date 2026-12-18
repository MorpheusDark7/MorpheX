using System.Windows;
using System.Windows.Input;
using Wpf.Ui.Controls;

namespace MorpheX.Views;

// Only the main shell receives a scrim. Desktop widgets remain transparent.
public class DialogWindow : Window
{
    private MainWindow? _shell;

    public DialogWindow()
    {
        Width = 484;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Tag = SymbolRegular.Info24;
        SetResourceReference(StyleProperty, "DialogSurface");
        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => Close()));
        InputBindings.Add(new KeyBinding(SystemCommands.CloseWindowCommand, Key.Escape, ModifierKeys.None));
    }

    public override void OnApplyTemplate()
    {
        if (GetTemplateChild("DialogHeader") is FrameworkElement old) old.MouseLeftButtonDown -= Drag;
        base.OnApplyTemplate();
        if (GetTemplateChild("DialogHeader") is FrameworkElement header) header.MouseLeftButtonDown += Drag;
    }

    private void Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        MaxHeight = Math.Min(SystemParameters.WorkArea.Height, Owner is MainWindow main ? main.ActualHeight : 760);
        MaxWidth = SystemParameters.WorkArea.Width;
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        if (Owner is MainWindow main && IsVisible)
        {
            _shell = main;
            main.DialogShade.Visibility = Visibility.Visible;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_shell != null && !_shell.OwnedWindows.OfType<DialogWindow>().Any(w => w != this && w.IsVisible))
            _shell.DialogShade.Visibility = Visibility.Collapsed;
        base.OnClosed(e);
    }
}
