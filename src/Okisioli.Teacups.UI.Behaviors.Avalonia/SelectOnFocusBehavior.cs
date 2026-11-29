using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.Xaml.Interactivity;

namespace Okisioli.Teacups.UI.Behaviors.Avalonia;

/// <summary>Selects all text in a <see cref="TextBox"/> each time it gains focus.</summary>
public sealed class SelectOnFocusBehavior : Behavior<TextBox>
{
    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject!.AddHandler(InputElement.GotFocusEvent, OnGotFocus, handledEventsToo: true);
    }

    protected override void OnDetaching()
    {
        AssociatedObject!.RemoveHandler(InputElement.GotFocusEvent, OnGotFocus);
        base.OnDetaching();
    }

    private void OnGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (AssociatedObject is not { IsFocused: true } textBox || e.Source != textBox)
            return;

        if (e.NavigationMethod != NavigationMethod.Pointer)
        {
            textBox.SelectAll();
            return;
        }

        // The pointer event that gave the text box focus can still move its caret.
        Dispatcher.UIThread.Post(() =>
        {
            if (AssociatedObject == textBox && textBox.IsFocused)
                textBox.SelectAll();
        }, DispatcherPriority.Input);
    }
}
