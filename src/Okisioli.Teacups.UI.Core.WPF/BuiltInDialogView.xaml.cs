using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Okisioli.Teacups.UI.Core.WPF;

internal sealed partial class BuiltInDialogView : UserControl
{
    public BuiltInDialogView() => InitializeComponent();

    private void FocusDialog(object sender, RoutedEventArgs args)
    {
        // WPF can reset the selection while the dialog is loading and taking focus.
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (Input.IsVisible)
            {
                Input.Focus();
                Input.SelectAll();
            }
            else if (!BodyHost.IsKeyboardFocusWithin)
            {
                Focus();
            }
        }, DispatcherPriority.Input);
    }

    private void ConfirmOnEnter(object sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter && DataContext is BuiltInDialog { EnterToConfirm: true } dialog)
        {
            args.Handled = true;
            dialog.Choose(DialogChoice.Confirm);
        }
    }

    private void Choose(object sender, RoutedEventArgs args)
    {
        if (DataContext is BuiltInDialog dialog && sender is Button { Tag: DialogChoice choice })
            dialog.Choose(choice);
    }
}
