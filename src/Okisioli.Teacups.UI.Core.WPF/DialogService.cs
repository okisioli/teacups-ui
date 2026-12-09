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
/// The positive button is the default action for Enter.
/// </remarks>
public class DialogService(Dispatcher dispatcher) : IDialogService
{
    /// <inheritdoc />
    public async Task<DialogResult> ShowDialogAsync(
        string title, Action<DialogBuilder>? configure = null, bool modal = true)
    {
        var dialog = new BuiltInDialog(title, configure);
        if (dialog.Body is { } body && !typeof(UserControl).IsAssignableFrom(body.Type))
        {
            throw new ArgumentException("The dialog view type must derive from System.Windows.Controls.UserControl.", nameof(configure));
        }

        return await ShowWindowAsync(dialog, modal);
    }

    /// <inheritdoc />
    public Task<DialogResult> ShowFullScreenDialogAsync<TViewModel, TView>(TViewModel viewModel, bool modal = false)
        where TViewModel : IDialogViewModel
        where TView : class, new() =>
        Task.FromException<DialogResult>(new NotSupportedException("Full-screen dialogs are only supported on Avalonia."));

    private async Task<DialogResult> ShowWindowAsync(BuiltInDialog dialog, bool modal)
    {
        var operation = dispatcher.InvokeAsync(ShowOnDispatcherAsync);
        return await operation.Task.Unwrap();

        async Task<DialogResult> ShowOnDispatcherAsync()
        {
            var completion = new TaskCompletionSource<DialogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var view = new BuiltInDialogView { DataContext = dialog };
            var bodyViewModel = dialog.Body?.ViewModel;
            if (dialog.Body is { } body)
            {
                view.BodyHost.Content = (UserControl)body.Create();
            }

            var window = new DialogWindow
            {
                Title = dialog.Title,
                Content = view
            };

            if (Application.Current is { } application && application.CheckAccess()
                && application.Windows.OfType<Window>().FirstOrDefault(candidate => candidate.IsActive) is { } owner)
            {
                window.Owner = owner;
                window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            window.Closed += (_, _) =>
            {
                completion.TrySetResult(dialog.GetDismissedResult());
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

            void OnBodyCloseRequested(object? sender, DialogResultEventArgs args) =>
                completion.TrySetResult(dialog.GetBodyResult(args.Outcome));

            dialog.CloseRequested += OnCloseRequested;
            if (bodyViewModel is not null)
                bodyViewModel.CloseRequested += OnBodyCloseRequested;

            try
            {
                if (view.BodyHost.Content is UserControl bodyView)
                    bodyView.DataContext = bodyViewModel;

                if (modal)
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
                dialog.CloseRequested -= OnCloseRequested;
                if (bodyViewModel is not null)
                    bodyViewModel.CloseRequested -= OnBodyCloseRequested;
                completion.TrySetResult(default);
            }
        }
    }
}
