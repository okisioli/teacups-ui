using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Xaml.Behaviors;

namespace Okisioli.Teacups.UI.Behaviors.WPF;

/// <summary>Clears the text of a text box or an editable autocomplete control on Escape.</summary>
/// <remarks>Attach to an editable control such as a ComboBox or directly to its text box.</remarks>
public sealed class ClearTextOnEscapeBehavior : Behavior<Control>
{
    public static readonly DependencyProperty SelectAllFirstProperty =
        DependencyProperty.Register(nameof(SelectAllFirst), typeof(bool), typeof(ClearTextOnEscapeBehavior),
            new PropertyMetadata(true));

    /// <summary>Gets or sets whether Escape selects the text before a second press clears it. Defaults to true.</summary>
    public bool SelectAllFirst
    {
        get => (bool)GetValue(SelectAllFirstProperty);
        set => SetValue(SelectAllFirstProperty, value);
    }

    protected override void OnAttached()
    {
        base.OnAttached();
        AssociatedObject.PreviewKeyDown += OnPreviewKeyDown;
    }

    protected override void OnDetaching()
    {
        AssociatedObject.PreviewKeyDown -= OnPreviewKeyDown;
        base.OnDetaching();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || Keyboard.Modifiers != ModifierKeys.None
            || Keyboard.FocusedElement is not TextBox { IsReadOnly: false, Text.Length: > 0 } editor)
            return;

        if (AssociatedObject is ComboBox { IsEditable: true } comboBox)
            comboBox.SetCurrentValue(ComboBox.IsDropDownOpenProperty, false);

        if (SelectAllFirst && editor.SelectionLength != editor.Text.Length)
            editor.SelectAll();
        else
            editor.SetCurrentValue(TextBox.TextProperty, string.Empty);

        e.Handled = true;
    }
}
