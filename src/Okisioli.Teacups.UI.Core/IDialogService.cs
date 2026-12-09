namespace Okisioli.Teacups.UI.Core;

/// <summary>
/// Shows built-in and custom dialogs using the platform's dialog host.
/// </summary>
public interface IDialogService
{
    /// <summary>Shows a centered dialog with a title, message, and optional single-line text input.</summary>
    /// <param name="title">The title to display.</param>
    /// <param name="message">The message to display.</param>
    /// <param name="configure">Configures the buttons and input field. An OK button is used if no buttons are configured.</param>
    /// <param name="modal">Whether to use the platform's modal presentation. Defaults to true.</param>
    /// <returns>The chosen button or dismissal, and the final text if the dialog contains an input field.</returns>
    Task<DialogResult> ShowDialogAsync(
        string title, string message, Action<DialogBuilder>? configure = null, bool modal = true);

    /// <summary>
    /// Shows the dialog for the specified view model.
    /// </summary>
    /// <typeparam name="TViewModel">The type of the dialog view model, which can request that the dialog close.</typeparam>
    /// <typeparam name="TView">A platform user control with a public parameterless constructor.</typeparam>
    /// <param name="viewModel">The view model to display in the dialog.</param>
    /// <param name="fullScreen">Uses the platform's full-screen presentation when true. Defaults to false.</param>
    /// <param name="modal">
    /// Whether the dialog is modal. When omitted or <see langword="null"/>, defaults to
    /// <see langword="true"/> on WPF and <see langword="false"/> on Avalonia.
    /// </param>
    /// <returns><see langword="true"/> when the dialog is accepted; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="viewModel"/> is null.</exception>
    /// <exception cref="ArgumentException"><typeparamref name="TView"/> is not a user control for this platform.</exception>
    /// <remarks>Use a separate view model instance for each open dialog. The first close request or platform dismissal determines the result.</remarks>
    Task<bool> ShowDialogAsync<TViewModel, TView>(
        TViewModel viewModel, bool fullScreen = false, bool? modal = null)
        where TViewModel : IDialogViewModel
        where TView : class, new();
}
