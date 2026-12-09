namespace Okisioli.Teacups.UI.Core;

/// <summary>Configures the buttons and optional input field of a built-in dialog.</summary>
public sealed class DialogBuilder
{
    internal DialogBuilder() { }

    internal string? PositiveLabel { get; private set; }
    internal string? NegativeLabel { get; private set; }
    internal string? NeutralLabel { get; private set; }
    internal string? InitialInput { get; private set; }

    /// <summary>Sets the label of the primary action and makes it the default button.</summary>
    public DialogBuilder Positive(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        PositiveLabel = label;
        return this;
    }

    /// <summary>Sets the label of the secondary action.</summary>
    public DialogBuilder Negative(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        NegativeLabel = label;
        return this;
    }

    /// <summary>Sets the label of the additional action.</summary>
    public DialogBuilder Neutral(string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        NeutralLabel = label;
        return this;
    }

    /// <summary>Adds a single-line text field with the supplied initial value.</summary>
    /// <remarks>The initial text is selected when the dialog opens.</remarks>
    public DialogBuilder WithInput(string initialValue = "")
    {
        ArgumentNullException.ThrowIfNull(initialValue);
        InitialInput = initialValue;
        return this;
    }
}
