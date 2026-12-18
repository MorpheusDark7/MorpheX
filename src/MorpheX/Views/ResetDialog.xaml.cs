using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace MorpheX.Views;

internal partial class ResetDialog : DialogWindow
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Stopwatch _elapsed = new();
    private bool _keyboard;

    public ResetDialog(Window owner)
    {
        InitializeComponent();
        Owner = owner;
        Tag = SymbolRegular.Warning24;
        Loaded += (_, _) => CancelButton.Focus();
        _timer.Tick += Tick;

        // A click, default action, key repeat or automation Invoke cannot confirm.
        HoldButton.PreviewMouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (_timer.IsEnabled) return;
            HoldButton.Focus();
            if (HoldButton.CaptureMouse()) Start(false);
        };
        HoldButton.PreviewMouseLeftButtonUp += (_, _) => Cancel();
        HoldButton.MouseLeave += (_, _) => { if (!_keyboard) Cancel(); };
        HoldButton.LostMouseCapture += (_, _) => Cancel();
        HoldButton.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Space) return;
            e.Handled = true;
            if (!e.IsRepeat && !_timer.IsEnabled && Keyboard.Modifiers == ModifierKeys.None) Start(true);
        };
        HoldButton.PreviewKeyUp += (_, e) => { if (e.Key == Key.Space) Cancel(); };
        HoldButton.LostKeyboardFocus += (_, _) => Cancel();
        Deactivated += (_, _) => Cancel();
        Closed += (_, _) => Cancel();
    }

    private void Start(bool keyboard)
    {
        _keyboard = keyboard;
        _elapsed.Restart();
        _timer.Start();
    }

    private void Cancel()
    {
        _timer.Stop();
        _elapsed.Reset();
        HoldProgress.Value = 0;
        if (HoldButton.IsMouseCaptured) HoldButton.ReleaseMouseCapture();
    }

    private void Tick(object? sender, EventArgs args)
    {
        bool held = _keyboard ? Keyboard.IsKeyDown(Key.Space) && HoldButton.IsKeyboardFocused
            : HoldButton.IsMouseCaptured && Mouse.LeftButton == MouseButtonState.Pressed &&
              new Rect(HoldButton.RenderSize).Contains(Mouse.GetPosition(HoldButton));
        var ms = _elapsed.ElapsedMilliseconds;
        // A suspended or stalled window must never complete a hold in the background.
        if (!IsActive || !held || ms - HoldProgress.Value > 500)
        {
            Cancel();
            return;
        }
        HoldProgress.Value = ms;
        if (ms < HoldProgress.Maximum) return;
        Cancel();
        DialogResult = true;
    }
}
