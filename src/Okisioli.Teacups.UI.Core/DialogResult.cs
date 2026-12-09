namespace Okisioli.Teacups.UI.Core;

/// <summary>The outcome of a dialog.</summary>
/// <param name="Choice">The action that ended the dialog.</param>
/// <param name="InputText">The final text on any outcome, or <see langword="null"/> when there is no input field.</param>
public readonly record struct DialogResult(DialogChoice Choice, string? InputText = null);
