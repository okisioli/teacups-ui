using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace Okisioli.Teacups.UI.Core.Avalonia;

internal sealed partial class BuiltInDialogView : UserControl
{
    public BuiltInDialogView()
    {
        InitializeComponent();

        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
        {
            Actions.UseSplitLayout = true;
            Actions.Classes.Add("split-actions");
            Actions.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
    }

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
