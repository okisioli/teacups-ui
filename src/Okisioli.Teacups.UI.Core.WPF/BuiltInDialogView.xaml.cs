using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Okisioli.Teacups.UI.Core.WPF;

internal sealed partial class BuiltInDialogView : UserControl
{
    public BuiltInDialogView() => InitializeComponent();

    private void FocusInput(object sender, RoutedEventArgs args)
    {
        // WPF can reset the selection while the dialog is loading and taking focus.
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (!Input.IsVisible)
                return;

            Input.Focus();
            Input.SelectAll();
        }, DispatcherPriority.Input);
    }

    private async void Choose(object sender, RoutedEventArgs args)
    {
        if (DataContext is BuiltInDialog dialog && sender is Button { Tag: DialogChoice choice })
            await dialog.ChooseAsync(choice);
    }
}
