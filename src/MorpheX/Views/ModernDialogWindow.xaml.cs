using System.Windows;
using Wpf.Ui.Controls;
using WpfApplication = System.Windows.Application;

namespace MorpheX.Views;

public enum ModernDialogIcon
{
    Info,
    Warning,
    Error,
    Question,
    Success
}

public partial class ModernDialogWindow : DialogWindow
{
    public bool Result { get; private set; }

    public ModernDialogWindow(
        string title,
        string heading,
        string message,
        string primaryText = "OK",
        string? secondaryText = null,
        ModernDialogIcon icon = ModernDialogIcon.Info,
        Window? owner = null)
    {
        InitializeComponent();

        if (owner != null)
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else if (WpfApplication.Current?.MainWindow != null && WpfApplication.Current.MainWindow.IsVisible)
        {
            Owner = WpfApplication.Current.MainWindow;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        Title = heading;
        System.Windows.Automation.AutomationProperties.SetName(this, $"{title} — {heading}");
        Tag = icon switch
        {
            ModernDialogIcon.Success => SymbolRegular.CheckmarkCircle24,
            ModernDialogIcon.Question => SymbolRegular.QuestionCircle24,
            ModernDialogIcon.Error => SymbolRegular.ErrorCircle24,
            ModernDialogIcon.Warning => SymbolRegular.Warning24,
            _ => SymbolRegular.Info24
        };
        MessageText.Text = message;
        PrimaryButton.Content = primaryText;
        SecondaryButton.Content = secondaryText;
        bool choice = !string.IsNullOrWhiteSpace(secondaryText);
        SecondaryButton.Visibility = choice ? Visibility.Visible : Visibility.Collapsed;
        PrimaryButton.IsDefault = !choice;
        if (choice && icon == ModernDialogIcon.Warning) PrimaryButton.Appearance = ControlAppearance.Danger;
        else PrimaryButton.SetResourceReference(BackgroundProperty, "MxActionBrush");
        Loaded += (_, _) =>
        {
            if (InputTextBox.IsVisible) return;
            if (choice) SecondaryButton.Focus();
            else PrimaryButton.Focus();
        };
    }

    private void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        Result = true;
        DialogResult = true;
    }

    public static string? Prompt(
        string title,
        string heading,
        string message,
        string defaultText = "",
        string primaryText = "Save",
        string secondaryText = "Cancel",
        ModernDialogIcon icon = ModernDialogIcon.Info,
        Window? owner = null)
    {
        var dlg = new ModernDialogWindow(title, heading, message, primaryText, secondaryText, icon, owner);
        dlg.InputTextBox.Visibility = Visibility.Visible;
        dlg.InputTextBox.Text = defaultText;
        dlg.PrimaryButton.IsDefault = true;
        System.Windows.Automation.AutomationProperties.SetName(dlg.InputTextBox, heading);
        dlg.Loaded += (_, _) =>
        {
            dlg.InputTextBox.Focus();
            dlg.InputTextBox.SelectAll();
        };
        dlg.ShowDialog();
        return dlg.Result ? dlg.InputTextBox.Text.Trim() : null;
    }

    public static bool Confirm(
        string title,
        string heading,
        string message,
        string primaryText = "Yes",
        string secondaryText = "No",
        ModernDialogIcon icon = ModernDialogIcon.Question,
        Window? owner = null)
    {
        var dlg = new ModernDialogWindow(title, heading, message, primaryText, secondaryText, icon, owner);
        dlg.ShowDialog();
        return dlg.Result;
    }

    public static void Information(
        string title,
        string heading,
        string message,
        string buttonText = "OK",
        Window? owner = null)
    {
        var dlg = new ModernDialogWindow(title, heading, message, buttonText, null, ModernDialogIcon.Info, owner);
        dlg.ShowDialog();
    }

    public static void Warning(
        string title,
        string heading,
        string message,
        string buttonText = "OK",
        Window? owner = null)
    {
        var dlg = new ModernDialogWindow(title, heading, message, buttonText, null, ModernDialogIcon.Warning, owner);
        dlg.ShowDialog();
    }

    public static void Error(
        string title,
        string heading,
        string message,
        string buttonText = "OK",
        Window? owner = null)
    {
        var dlg = new ModernDialogWindow(title, heading, message, buttonText, null, ModernDialogIcon.Error, owner);
        dlg.ShowDialog();
    }

    public static void Success(
        string title,
        string heading,
        string message,
        string buttonText = "OK",
        Window? owner = null)
    {
        var dlg = new ModernDialogWindow(title, heading, message, buttonText, null, ModernDialogIcon.Success, owner);
        dlg.ShowDialog();
    }
}
