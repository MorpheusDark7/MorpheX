using System.Windows;
using Wpf.Ui.Controls;

namespace MorpheX.Views;

public enum ProfileAction { Create, Rename, Copy }

public partial class ProfileNameDialog : DialogWindow
{
    public string ProfileName { get; private set; } = string.Empty;

    public ProfileNameDialog(string currentName, ProfileAction action = ProfileAction.Create)
    {
        InitializeComponent();
        (Title, Tag, DescriptionLabel.Text, OkButton.Content) = action switch
        {
            ProfileAction.Rename => ("Rename profile", SymbolRegular.Edit24,
                "Only the name will change. Your desktop layout stays the same.", "Rename"),
            ProfileAction.Copy => ("Save as copy", SymbolRegular.Copy24,
                "Copy the current widgets, wallpapers and settings into a separate profile.", "Save copy"),
            _ => ("New profile", SymbolRegular.Layer24,
                "Start with no widgets or wallpapers. Your current desktop will be saved before you switch.", "Create profile")
        };
        InputBox.Text = currentName;
        Loaded += (_, _) => { InputBox.Focus(); InputBox.SelectAll(); };
    }

    private void InputBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        CharCounter.Text = $"{InputBox.Text.Length} / {InputBox.MaxLength}";
        if (OkButton != null) OkButton.IsEnabled = !string.IsNullOrWhiteSpace(InputBox.Text);
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        ProfileName = InputBox.Text.Trim();
        if (ProfileName.Length > 0) DialogResult = true;
    }
}
