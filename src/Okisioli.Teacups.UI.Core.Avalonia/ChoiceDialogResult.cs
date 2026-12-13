namespace Okisioli.Teacups.UI.Core.Avalonia;

/// <summary>The outcome of an Avalonia choice dialog.</summary>
/// <typeparam name="T">The type of the options.</typeparam>
/// <param name="Choice">The action that closed the dialog. Immediate selection returns <see cref="DialogChoice.Positive"/>.</param>
/// <param name="SelectedIndex">The zero-based index of the selected option, or null if no option was selected or the dialog was dismissed.</param>
/// <param name="SelectedItem">The original selected option, or the default value of <typeparamref name="T"/> when there is no selection.</param>
public readonly record struct ChoiceDialogResult<T>(DialogChoice Choice, int? SelectedIndex, T? SelectedItem);
