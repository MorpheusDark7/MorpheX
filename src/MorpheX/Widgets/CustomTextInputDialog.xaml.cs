using System.Windows;
using System.Windows.Input;

namespace MorpheX.Widgets;

public partial class CustomTextInputDialog : Window
{
    public string EnteredText { get; private set; } = string.Empty;

    public CustomTextInputDialog(string currentText)
    {
        InitializeComponent();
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

    private void InputBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; Ok_Click(sender, e); }
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        EnteredText = InputBox.Text.Trim();
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}
