using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Okisioli.Teacups.UI.Core.Avalonia;

internal sealed partial class BuiltInDialogView : UserControl
{
    public BuiltInDialogView() => InitializeComponent();

    private void FocusInput(object? sender, RoutedEventArgs args)
    {
        if (!Input.IsVisible)
            return;

        Input.Focus();
        Input.SelectAll();
    }

    private void Choose(object? sender, RoutedEventArgs args)
    {
        if (DataContext is BuiltInDialog dialog && sender is Button { Tag: DialogChoice choice })
            dialog.Choose(choice);
    }
}
