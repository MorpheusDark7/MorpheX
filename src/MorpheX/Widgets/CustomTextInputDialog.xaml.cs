using System.Windows;
using MorpheX.Views;

namespace MorpheX.Widgets;

public partial class CustomTextInputDialog : DialogWindow
{
    public string EnteredText { get; private set; } = string.Empty;

    public CustomTextInputDialog(string currentText)
    {
        InitializeComponent();
        Tag = Wpf.Ui.Controls.SymbolRegular.Edit24;
        InputBox.Text = currentText;
        InputBox.SelectAll();
        Loaded += (_, _) => InputBox.Focus();
    }

    private void InputBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        int len = InputBox.Text.Length;
        CharCounter.Text = len + " / 20";
        CharCounter.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty,
            len >= 18 ? "TextFillColorPrimaryBrush" : "TextFillColorSecondaryBrush");
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        EnteredText = InputBox.Text.Trim();
        DialogResult = true;
    }
}
