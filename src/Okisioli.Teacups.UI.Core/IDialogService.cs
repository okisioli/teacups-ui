namespace Okisioli.Teacups.UI.Core;

/// <summary>Shows dialogs in the platform's dialog host.</summary>
public interface IDialogService
{
    /// <summary>Shows a titled dialog with optional body content and standard buttons.</summary>
    /// <param name="title">The title to display.</param>
    /// <param name="configure">Configures the message, embedded view, input field, and buttons.
    /// With no configured actions, the dialog uses OK to confirm. Cancel and Alternative require an explicit Confirm action.</param>
    /// <param name="modal">Whether to block dismissal with Escape or system Back. Defaults to true.</param>
    /// <returns>The action or dismissal, and the final text if there is a standard input field.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="title"/> is null.</exception>
    /// <exception cref="ArgumentException">The view type is not a user control for this platform,
    /// or Cancel or Alternative was configured without Confirm.</exception>
    Task<DialogResult> ShowDialogAsync(string title, Action<DialogBuilder>? configure = null, bool modal = true);

    /// <summary>Shows an Avalonia view as a full-screen page. The view owns its content and actions.</summary>
    /// <typeparam name="TViewModel">The view model that can request closure.</typeparam>
    /// <typeparam name="TView">An Avalonia user control with a public parameterless constructor.</typeparam>
    /// <param name="viewModel">The view model for the dialog.</param>
    /// <returns>The requested action, or <see cref="DialogChoice.Dismissed"/> after Escape or Back.</returns>
    /// <exception cref="NotSupportedException">The platform does not support full-screen dialogs.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="viewModel"/> is null.</exception>
    /// <exception cref="ArgumentException"><typeparamref name="TView"/> is not an Avalonia user control.</exception>
    /// <remarks>Use a separate view model instance for each open dialog. The first close request or platform dismissal determines the result.</remarks>
    Task<DialogResult> ShowFullScreenDialogAsync<TViewModel, TView>(TViewModel viewModel)
        where TViewModel : IDialogViewModel
        where TView : class, new();
}
