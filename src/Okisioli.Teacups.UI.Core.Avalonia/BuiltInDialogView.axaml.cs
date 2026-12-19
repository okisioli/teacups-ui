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
        AddHandler(KeyDownEvent, OnActionKeyDown, RoutingStrategies.Tunnel);

        if (OperatingSystem.IsAndroid() || OperatingSystem.IsIOS())
        {
            Actions.UseSplitLayout = true;
            Actions.Classes.Add("split-actions");
            Actions.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        ConfirmOnEnter(e);
    }

    private void OnActionKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is Button button && Actions.Children.Contains(button))
            ConfirmOnEnter(e);
    }

    private void ConfirmOnEnter(KeyEventArgs e)
    {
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
