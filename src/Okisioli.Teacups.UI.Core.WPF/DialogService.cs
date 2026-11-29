using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Okisioli.Teacups.UI.Core;

namespace Okisioli.Teacups.UI.Core.WPF;

/// <summary>
/// Shows WPF user controls in a library-owned modal dialog window.
/// </summary>
/// <param name="dispatcher">The dispatcher for the WPF UI thread.</param>
/// <remarks>
/// The dialog centers on the active application window on the supplied dispatcher, or on the screen
/// when there is no such window. Closing the window or pressing Escape cancels the dialog.
/// Set <see cref="Button.IsDefault"/> on the view's confirmation button to enable Enter.
/// </remarks>
public class DialogService(Dispatcher dispatcher) : IDialogService
{
    /// <inheritdoc />
    public async Task<bool> ShowDialogAsync<TViewModel, TView>(TViewModel viewModel, bool fullScreen = false)
        where TViewModel : IDialogViewModel
        where TView : class, new()
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (!typeof(UserControl).IsAssignableFrom(typeof(TView)))
        {
            throw new ArgumentException("The dialog view type must derive from System.Windows.Controls.UserControl.", nameof(TView));
        }

        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var operation = dispatcher.InvokeAsync(() =>
        {
            var view = (UserControl)(object)new TView();

            var window = new DialogWindow
            {
                Content = view
            };

            if (Application.Current is { } application && application.CheckAccess()
                && application.Windows.OfType<Window>().FirstOrDefault(candidate => candidate.IsActive) is { } owner)
            {
                window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            if (fullScreen)
            {
                window.SizeToContent = SizeToContent.Manual;
                window.WindowState = WindowState.Maximized;
            }

            window.Closed += (_, _) => completion.TrySetResult(false);
            _ = completion.Task.ContinueWith(
                _ => dispatcher.BeginInvoke(() =>
                {
                    if (window.IsVisible)
                    {
                        window.Close();
                    }
                }),
                TaskScheduler.Default);

            void OnCloseRequested(object? sender, DialogResultEventArgs args) => completion.TrySetResult(args.Result);

            viewModel.CloseRequested += OnCloseRequested;
            try
            {
                view.DataContext = viewModel;
                window.ShowDialog();
            }
            finally
            {
                viewModel.CloseRequested -= OnCloseRequested;
                completion.TrySetResult(false);
            }
        });

        await operation.Task;
        return await completion.Task;
    }
}
