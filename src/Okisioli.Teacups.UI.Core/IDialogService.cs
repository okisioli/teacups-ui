namespace Okisioli.Teacups.UI.Core;

/// <summary>
/// Provides a platform-specific way to show a dialog view for a view model.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Shows the dialog for the specified view model.
    /// </summary>
    /// <typeparam name="TViewModel">The type of the dialog view model.</typeparam>
    /// <typeparam name="TView">A platform user control with a public parameterless constructor.</typeparam>
    /// <param name="viewModel">The view model to display in the dialog.</param>
    /// <param name="fullScreen">Uses the platform's full-screen presentation when true. Defaults to false.</param>
    /// <returns><see langword="true"/> when the dialog is accepted; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentException"><typeparamref name="TView"/> is not a user control for this platform.</exception>
    Task<bool> ShowDialogAsync<TViewModel, TView>(TViewModel viewModel, bool fullScreen = false)
        where TView : class, new();

    /// <summary>
    /// Creates and shows a dialog view model with a completion mediator scoped to that dialog instance.
    /// </summary>
    /// <typeparam name="TViewModel">The type of the dialog view model.</typeparam>
    /// <typeparam name="TView">A platform user control with a public parameterless constructor.</typeparam>
    /// <param name="viewModelFactory">Creates the view model that will use the supplied completion mediator.</param>
    /// <param name="fullScreen">Uses the platform's full-screen presentation when true. Defaults to false.</param>
    /// <returns><see langword="true"/> when the dialog is accepted; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentException"><typeparamref name="TView"/> is not a user control for this platform.</exception>
    /// <remarks>
    /// Use this overload when the view model needs to control the result.
    /// Call <see cref="IDialogCompletion.Confirm"/> or <see cref="IDialogCompletion.Cancel"/>
    /// from the view model's commands using the completion object passed to the factory.
    /// </remarks>
    Task<bool> ShowDialogAsync<TViewModel, TView>(Func<IDialogCompletion, TViewModel> viewModelFactory, bool fullScreen = false)
        where TView : class, new();
}
