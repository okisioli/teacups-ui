using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Okisioli.Teacups.UI.Core.Avalonia;

internal sealed partial class BuiltInDialogView : UserControl
{
    public BuiltInDialogView()
    {
        InitializeComponent();

        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
        {
            Actions.UseSplitLayout = true;
            Actions.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Enter && DataContext is BuiltInDialog { EnterToConfirm: true } dialog)
        {
            e.Handled = true;
            dialog.Choose(DialogChoice.Confirm);
        }
    }

    private void FocusDialog(object? sender, RoutedEventArgs args)
    {
        if (Input.IsVisible)
        {
            Input.Focus();
            Input.SelectAll();
        }
        else if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not Visual focused ||
            (focused != this && !this.IsVisualAncestorOf(focused)))
        {
            Focus();
        }
    }

    private void Choose(object? sender, RoutedEventArgs args)
    {
        if (DataContext is BuiltInDialog dialog && sender is Button { Tag: DialogChoice choice })
            dialog.Choose(choice);
    }
}
