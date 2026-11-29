namespace Okisioli.Teacups.UI.Core;

/// <summary>Carries the requested outcome of a dialog.</summary>
/// <param name="outcome">The requested outcome.</param>
public sealed class DialogResultEventArgs(DialogResult outcome) : EventArgs
{
    /// <summary>Creates an acceptance or cancellation request for a custom dialog.</summary>
    public DialogResultEventArgs(bool result)
        : this(new DialogResult(result ? DialogChoice.Positive : DialogChoice.Negative)) { }

    /// <summary>Gets the requested outcome.</summary>
    public DialogResult Outcome { get; } = outcome;

    /// <summary>Gets whether the dialog should be accepted.</summary>
    public bool Result => Outcome.Choice == DialogChoice.Positive;
}
