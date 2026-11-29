using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Xaml.Behaviors;

namespace Okisioli.Teacups.UI.Behaviors.WPF;

/// <summary>Selects all text in a <see cref="TextBox"/> each time it gains keyboard focus.</summary>
public sealed class SelectOnFocusBehavior : Behavior<TextBox>
{
    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject.AddHandler(Keyboard.GotKeyboardFocusEvent,
            new KeyboardFocusChangedEventHandler(OnGotKeyboardFocus), handledEventsToo: true);
    }

    protected override void OnDetaching()
    {
        AssociatedObject.RemoveHandler(Keyboard.GotKeyboardFocusEvent,
            new KeyboardFocusChangedEventHandler(OnGotKeyboardFocus));
        base.OnDetaching();
    }

    private void OnGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        var textBox = AssociatedObject;
        if (e.NewFocus != textBox)
            return;

        // WPF can place the caret after raising the focus event for a mouse click.
        textBox.Dispatcher.InvokeAsync(() =>
        {
            if (AssociatedObject == textBox && textBox.IsKeyboardFocused)
                textBox.SelectAll();
        }, DispatcherPriority.Input);
    }
}
