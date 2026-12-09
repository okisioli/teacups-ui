using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Okisioli.Teacups.UI.Core;

namespace Okisioli.Teacups.UI.Core.WPF;

/// <summary>
/// Shows WPF user controls in a library-owned dialog window.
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
    public Task<DialogResult> ShowDialogAsync(
        string title, string message, Action<DialogBuilder>? configure = null, bool modal = true)
    {
        var dialog = new BuiltInDialog(title, message, configure);
        return ShowWindowAsync(dialog, () => new BuiltInDialogView(), false, modal, dialog);
    }

    /// <inheritdoc />
    public async Task<bool> ShowDialogAsync<TViewModel, TView>(
        TViewModel viewModel, bool fullScreen = false, bool? modal = null)
        where TViewModel : IDialogViewModel
        where TView : class, new()
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (!typeof(UserControl).IsAssignableFrom(typeof(TView)))
        {
            throw new ArgumentException("The dialog view type must derive from System.Windows.Controls.UserControl.", nameof(TView));
        }

        var result = await ShowWindowAsync(viewModel, () => (UserControl)(object)new TView(), fullScreen, modal);
        return result.Choice == DialogChoice.Positive;
    }

    private async Task<DialogResult> ShowWindowAsync(
        IDialogViewModel viewModel, Func<UserControl> createView, bool fullScreen, bool? modal,
        BuiltInDialog? builtInDialog = null)
    {
        var operation = dispatcher.InvokeAsync(ShowOnDispatcherAsync);
        return await operation.Task.Unwrap();

        async Task<DialogResult> ShowOnDispatcherAsync()
        {
            var completion = new TaskCompletionSource<DialogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var view = createView();

            var window = new DialogWindow
            {
                Content = view
            };
            if (builtInDialog is not null)
            {
                window.Title = builtInDialog.Title;
            }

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

            window.Closed += (_, _) =>
            {
                completion.TrySetResult(builtInDialog?.GetDismissedResult() ?? default);
                closed.TrySetResult();
            };
            _ = completion.Task.ContinueWith(
                _ => dispatcher.BeginInvoke(() =>
                {
                    if (window.IsVisible)
                    {
                        window.Close();
                    }
                }),
                TaskScheduler.Default);

            void OnCloseRequested(object? sender, DialogResultEventArgs args) => completion.TrySetResult(args.Outcome);

            viewModel.CloseRequested += OnCloseRequested;
            try
            {
                view.DataContext = viewModel;
                if (modal ?? true)
                {
                    window.ShowDialog();
                }
                else
                {
                    window.Show();
                }

                await closed.Task;
                return await completion.Task;
            }
            finally
            {
                viewModel.CloseRequested -= OnCloseRequested;
                completion.TrySetResult(default);
            }
        }
    }
}
