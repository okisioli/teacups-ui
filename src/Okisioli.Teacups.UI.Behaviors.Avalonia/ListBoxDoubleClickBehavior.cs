using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using Okisioli.Teacups.Core;

namespace Okisioli.Teacups.UI.Behaviors.Avalonia;

/// <summary>Responds when a list box item is double-tapped or double-clicked.</summary>
public sealed class ListBoxDoubleClickBehavior : Behavior<ListBox>
{
    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<ListBoxDoubleClickBehavior, ICommand?>(nameof(Command));

    /// <summary>Gets or sets the optional command, which receives the double-tapped or double-clicked item's data context.</summary>
    public ICommand? Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    /// <summary>Occurs after a valid item gesture, following the optional command.</summary>
    /// <remarks>
    /// The event argument's Item is the clicked item's data context. If the command rejects
    /// that data context, the event is skipped.
    /// </remarks>
    public event EventHandler<EventArgs<object?>>? ItemDoubleClicked;

    protected override void OnAttached()
    {
        AssociatedObject!.DoubleTapped += OnDoubleTapped;
        base.OnAttached();
    }

    protected override void OnDetaching()
    {
        AssociatedObject!.DoubleTapped -= OnDoubleTapped;
        base.OnDetaching();
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs eventArgs)
    {
        if (eventArgs.Source is not Visual source)
            return;

        var item = FindAncestor<ListBoxItem>(source);
        var command = Command;
        if (item is null || (command is null && ItemDoubleClicked is null))
            return;

        var parameter = item.DataContext;
        if (command is not null && !command.CanExecute(parameter))
            return;

        command?.Execute(parameter);
        ItemDoubleClicked?.Invoke(this, new EventArgs<object?>(parameter));
        eventArgs.Handled = true;
    }

    private static T? FindAncestor<T>(Visual current)
        where T : Visual
    {
        while (current is not T)
        {
            var parent = current.GetVisualParent();

            if (parent is null)
                return null;

            current = parent;
        }

        return (T)current;
    }
}
