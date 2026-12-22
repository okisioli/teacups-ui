using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Xaml.Behaviors;
using Okisioli.Teacups.Core;

namespace Okisioli.Teacups.UI.Behaviors.WPF;

/// <summary>Responds when a list box item is double-clicked.</summary>
public sealed class ListBoxDoubleClickBehavior : Behavior<ListBox>
{
    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(
            nameof(Command),
            typeof(ICommand),
            typeof(ListBoxDoubleClickBehavior));

    /// <summary>Gets or sets the optional command, which receives the double-clicked item's data context.</summary>
    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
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
        AssociatedObject.MouseDoubleClick += OnMouseDoubleClick;
        base.OnAttached();
    }

    protected override void OnDetaching()
    {
        AssociatedObject.MouseDoubleClick -= OnMouseDoubleClick;
        base.OnDetaching();
    }

    private void OnMouseDoubleClick(object sender, MouseButtonEventArgs eventArgs)
    {
        if (eventArgs.OriginalSource is not DependencyObject source)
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

    private static T? FindAncestor<T>(DependencyObject current)
        where T : DependencyObject
    {
        while (current is not T)
        {
            var parent = VisualTreeHelper.GetParent(current);

            if (parent is null)
                return null;

            current = parent;
        }

        return (T)current;
    }
}
