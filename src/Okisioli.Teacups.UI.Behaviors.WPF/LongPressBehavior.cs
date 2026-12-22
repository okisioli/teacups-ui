using System.Windows;
using System.Windows.Input;
using Microsoft.Xaml.Behaviors;
using Okisioli.Teacups.Core;

namespace Okisioli.Teacups.UI.Behaviors.WPF;

/// <summary>Responds after the user presses and holds the associated control.</summary>
public sealed class LongPressBehavior : Behavior<FrameworkElement>
{
    private CancellationTokenSource? cancellationTokenSource;
    private bool hasInvoked;

    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(
            nameof(Command),
            typeof(ICommand),
            typeof(LongPressBehavior));

    public static readonly DependencyProperty DurationProperty =
        DependencyProperty.Register(
            nameof(Duration),
            typeof(TimeSpan),
            typeof(LongPressBehavior),
            new PropertyMetadata(TimeSpan.FromMilliseconds(500)));

    /// <summary>Gets or sets the optional command, which receives the associated control's data context.</summary>
    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    /// <summary>Gets or sets how long to hold before processing a long press. Defaults to 500 milliseconds.</summary>
    public TimeSpan Duration
    {
        get => (TimeSpan)GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    /// <summary>Occurs when the hold duration elapses, following the optional command.</summary>
    /// <remarks>
    /// The event argument's Item is the associated control's data context. If the command rejects
    /// that data context, the event is skipped.
    /// </remarks>
    public event EventHandler<EventArgs<object?>>? LongPressed;

    protected override void OnAttached()
    {
        AssociatedObject.PreviewMouseLeftButtonDown += OnMouseLeftButtonDown;
        AssociatedObject.PreviewMouseLeftButtonUp += OnMouseLeftButtonUp;
        AssociatedObject.MouseLeave += OnMouseLeave;
        AssociatedObject.LostMouseCapture += OnLostMouseCapture;
        base.OnAttached();
    }

    protected override void OnDetaching()
    {
        CancelPress();
        AssociatedObject.PreviewMouseLeftButtonDown -= OnMouseLeftButtonDown;
        AssociatedObject.PreviewMouseLeftButtonUp -= OnMouseLeftButtonUp;
        AssociatedObject.MouseLeave -= OnMouseLeave;
        AssociatedObject.LostMouseCapture -= OnLostMouseCapture;
        base.OnDetaching();
    }

    private async void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs eventArgs)
    {
        CancelPress();
        cancellationTokenSource = new CancellationTokenSource();
        hasInvoked = false;
        var cancellationToken = cancellationTokenSource.Token;

        try
        {
            await Task.Delay(Duration, cancellationToken);
        }
        catch (TaskCanceledException)
        {
            return;
        }

        if (cancellationToken.IsCancellationRequested || AssociatedObject is not { } associatedObject)
            return;

        var command = Command;
        if (command is null && LongPressed is null)
            return;

        var parameter = associatedObject.DataContext;
        if (command is not null && !command.CanExecute(parameter))
            return;

        hasInvoked = true;
        command?.Execute(parameter);
        LongPressed?.Invoke(this, new EventArgs<object?>(parameter));
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs eventArgs)
    {
        CancelPress();

        if (hasInvoked)
            eventArgs.Handled = true;
    }

    private void OnMouseLeave(object sender, MouseEventArgs eventArgs)
    {
        CancelPress();
    }

    private void OnLostMouseCapture(object sender, MouseEventArgs eventArgs)
    {
        CancelPress();
    }

    private void CancelPress()
    {
        cancellationTokenSource?.Cancel();
        cancellationTokenSource?.Dispose();
        cancellationTokenSource = null;
    }
}
