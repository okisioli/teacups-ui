using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Xaml.Interactivity;
using Okisioli.Teacups.Core;

namespace Okisioli.Teacups.UI.Behaviors.Avalonia;

/// <summary>Clears the text of a text box or autocomplete box on Escape.</summary>
public sealed class ClearTextOnEscapeBehavior : Behavior<Control>
{
    public static readonly StyledProperty<bool> SelectAllFirstProperty =
        AvaloniaProperty.Register<ClearTextOnEscapeBehavior, bool>(nameof(SelectAllFirst), true);

    /// <summary>Gets or sets whether Escape selects the text before a second press clears it. Defaults to true.</summary>
    public bool SelectAllFirst
    {
        get => GetValue(SelectAllFirstProperty);
        set => SetValue(SelectAllFirstProperty, value);
    }

    /// <summary>Occurs after Escape selects all text when <see cref="SelectAllFirst"/> is enabled.</summary>
    public event EventHandler? AllTextSelected;

    /// <summary>Occurs after Escape clears the text. The event argument's Item is the previous text.</summary>
    public event EventHandler<EventArgs<string>>? TextCleared;

    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject!.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnDetaching()
    {
        AssociatedObject!.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
        base.OnDetaching();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None
            || e.Source is not TextBox { IsReadOnly: false, Text.Length: > 0 } editor)
            return;

        if (AssociatedObject is AutoCompleteBox autocomplete)
            autocomplete.SetCurrentValue(AutoCompleteBox.IsDropDownOpenProperty, false);
        else if (AssociatedObject != editor)
            return;

        if (SelectAllFirst && editor.SelectedText.Length != editor.Text!.Length)
        {
            editor.SelectAll();
            AllTextSelected?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            var previousText = editor.Text ?? string.Empty;
            editor.SetCurrentValue(TextBox.TextProperty, string.Empty);
            TextCleared?.Invoke(this, new EventArgs<string>(previousText));
        }

        e.Handled = true;
    }
}
