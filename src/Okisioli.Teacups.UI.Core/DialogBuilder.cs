namespace Okisioli.Teacups.UI.Core;

/// <summary>Configures the content and standard buttons of a dialog.</summary>
public sealed class DialogBuilder
{
    internal DialogBuilder() { }

    internal string? PositiveLabel { get; private set; }
    internal string? NegativeLabel { get; private set; }
    internal string? NeutralLabel { get; private set; }
    internal string? InitialInput { get; private set; }

    internal string? MessageText { get; private set; }
    internal (Type Type, Func<object> Create, IDialogViewModel ViewModel)? Body { get; private set; }

    /// <summary>Displays a message above the embedded view and standard buttons.</summary>
    public DialogBuilder Message(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        MessageText = message;
        return this;
    }

    /// <summary>Embeds a platform user control above the standard buttons.</summary>
    /// <typeparam name="TViewModel">The view model for the embedded view.</typeparam>
    /// <typeparam name="TView">A platform user control with a public parameterless constructor.</typeparam>
    /// <param name="viewModel">The data context of the embedded view. Use a fresh instance for each open dialog.</param>
    public DialogBuilder View<TViewModel, TView>(TViewModel viewModel)
        where TViewModel : IDialogViewModel
        where TView : class, new()
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        Body = (typeof(TView), static () => new TView(), viewModel);
        return this;
    }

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
