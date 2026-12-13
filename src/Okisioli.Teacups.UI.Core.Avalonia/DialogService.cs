using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.VisualTree;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Okisioli.Teacups.UI.Core;

namespace Okisioli.Teacups.UI.Core.Avalonia;

/// <summary>
/// Shows Avalonia user controls in a centered drawer sheet or as full-screen navigation pages.
/// </summary>
/// <param name="navigationPage">The navigation page that hosts the dialog.</param>
/// <param name="dialogSheet">The shell's drawer sheet reserved for dialogs.</param>
/// <param name="confirmOnBackNavigation">
/// <see langword="true"/> to confirm when back navigation pops the dialog page.
/// <see langword="false"/> to cancel.
/// </param>
/// <remarks>
/// For the default centered presentation, wrap the navigation page in the dialog sheet at app startup.
/// The centered dialog uses the sheet's built-in top slide with a fade-in.
/// Modal dialogs stay open on outside presses, Back navigation, and Escape.
/// The positive button on a standard dialog is the default action for Enter.
/// </remarks>
public class DialogService(NavigationPage navigationPage, DrawerSheet dialogSheet, bool confirmOnBackNavigation) : IDialogService
{
    /// <inheritdoc />
    public async Task<DialogResult> ShowDialogAsync(
        string title, Action<DialogBuilder>? configure = null, bool modal = true)
    {
        var dialog = new BuiltInDialog(title, configure);
        var view = new BuiltInDialogView();
        if (dialog.Body is { } body)
        {
            if (!typeof(UserControl).IsAssignableFrom(body.Type))
            {
                throw new ArgumentException("The dialog view type must derive from Avalonia.Controls.UserControl.", nameof(configure));
            }

            view.BodyHost.Content = (UserControl)body.Create();
        }

        return await ShowViewAsync(dialog, view, fullScreen: false, modal, dialog);
    }

    /// <summary>Shows a single-selection list in a near-full-screen dialog.</summary>
    /// <typeparam name="T">The type of the options.</typeparam>
    /// <param name="title">The title to display.</param>
    /// <param name="options">The options in display order. Labels come from their string representations.</param>
    /// <param name="configure">Configures a message and standard action buttons. With no buttons, selecting an option confirms it immediately.</param>
    /// <param name="modal">Whether to prevent outside presses, Back, and Escape from dismissing the dialog. Defaults to true.</param>
    /// <returns>The action that closed the dialog and the selected option, if any.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="title"/> or <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException">The options list is empty, or the configuration adds text input or a custom view.</exception>
    public async Task<ChoiceDialogResult<T>> ShowChoiceDialogAsync<T>(
        string title, IList<T> options, Action<DialogBuilder>? configure = null, bool modal = true)
    {
        ArgumentNullException.ThrowIfNull(options);
        var items = options.ToArray();
        if (items.Length == 0)
            throw new ArgumentException("Supply at least one option.", nameof(options));

        var dialog = new BuiltInDialog(title, configure, defaultPositive: false);
        if (dialog.HasInput || dialog.HasBody)
            throw new ArgumentException("A choice dialog supports a message and action buttons.", nameof(configure));

        var labels = items.Select(item => item?.ToString() ?? string.Empty);
        var view = new ChoiceDialogView(labels);
        var result = await ShowViewAsync(dialog, view, fullScreen: false, modal, dialog, inset: true);
        var selectedIndex = result.Choice == DialogChoice.Dismissed ? null : view.ResultIndex;
        return new ChoiceDialogResult<T>(result.Choice, selectedIndex, selectedIndex is int index ? items[index] : default);
    }

    /// <inheritdoc />
    public async Task<DialogResult> ShowFullScreenDialogAsync<TViewModel, TView>(TViewModel viewModel, bool modal = false)
        where TViewModel : IDialogViewModel
        where TView : class, new()
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (!typeof(UserControl).IsAssignableFrom(typeof(TView)))
        {
            throw new ArgumentException("The dialog view type must derive from Avalonia.Controls.UserControl.", nameof(TView));
        }

        return await ShowViewAsync(viewModel, (UserControl)(object)new TView(), fullScreen: true, modal);
    }

    private async Task<DialogResult> ShowViewAsync(
        IDialogViewModel viewModel, UserControl view, bool fullScreen, bool modal, BuiltInDialog? dialog = null, bool inset = false)
    {
        var completion = new TaskCompletionSource<DialogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnCloseRequested(object? sender, DialogResultEventArgs args) => completion.TrySetResult(args.Outcome);

        void OnBodyCloseRequested(object? sender, DialogResultEventArgs args) =>
            completion.TrySetResult(dialog!.GetBodyResult(args.Outcome));

        var bodyViewModel = dialog?.Body?.ViewModel;
        viewModel.CloseRequested += OnCloseRequested;
        if (bodyViewModel is not null)
            bodyViewModel.CloseRequested += OnBodyCloseRequested;

        try
        {
            view.DataContext = viewModel;
            if (view is BuiltInDialogView { BodyHost.Content: UserControl bodyView })
                bodyView.DataContext = bodyViewModel;

            return fullScreen
                ? await ShowPageAsync(view, completion, modal)
                : await ShowSheetAsync(view, completion, modal, dialog, inset);
        }
        finally
        {
            viewModel.CloseRequested -= OnCloseRequested;
            if (bodyViewModel is not null)
                bodyViewModel.CloseRequested -= OnBodyCloseRequested;
        }
    }

    private async Task<DialogResult> ShowSheetAsync(
        UserControl view, TaskCompletionSource<DialogResult> completion, bool modal, BuiltInDialog? dialog, bool inset)
    {
        if (!dialogSheet.IsAttachedToVisualTree() || dialogSheet.SheetContent is not null || dialogSheet.IsExpanded)
        {
            return GetDismissedResult();
        }

        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        DialogResult GetDismissedResult() => dialog?.GetDismissedResult() ?? default;

        void OnSheetChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
        {
            if (args.Property == DrawerSheet.IsExpandedProperty && !dialogSheet.IsExpanded)
            {
                completion.TrySetResult(GetDismissedResult());
            }
        }

        void OnSheetClosed(object? sender, EventArgs args) => closed.TrySetResult();

        void OnSheetDetached(object? sender, VisualTreeAttachmentEventArgs args)
        {
            completion.TrySetResult(GetDismissedResult());
            closed.TrySetResult();
        }

        dialogSheet.PropertyChanged += OnSheetChanged;
        dialogSheet.SheetClosed += OnSheetClosed;
        dialogSheet.DetachedFromVisualTree += OnSheetDetached;
        try
        {
            dialogSheet.SheetHorizontalAlignment = inset ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
            dialogSheet.SheetVerticalAlignment = inset ? VerticalAlignment.Stretch : VerticalAlignment.Center;
            dialogSheet.Placement = Dock.Top;
            dialogSheet.Fade = true;
            dialogSheet.IsModal = modal;
            dialogSheet.Classes.Add("dialog-surface");
            if (inset)
                dialogSheet.Classes.Add("inset-dialog");
            dialogSheet.SheetContent = view;
            dialogSheet.IsExpanded = true;
            var result = await completion.Task;
            dialogSheet.IsExpanded = false;
            await closed.Task;
            return result;
        }
        finally
        {
            dialogSheet.PropertyChanged -= OnSheetChanged;
            dialogSheet.SheetClosed -= OnSheetClosed;
            dialogSheet.DetachedFromVisualTree -= OnSheetDetached;
            dialogSheet.IsExpanded = false;
            dialogSheet.SheetContent = null;
            dialogSheet.Classes.Remove("inset-dialog");
            dialogSheet.Classes.Remove("dialog-surface");
        }
    }

    private async Task<DialogResult> ShowPageAsync(
        UserControl view, TaskCompletionSource<DialogResult> completion, bool modal)
    {
        var page = new ContentPage
        {
            Content = view,
            Focusable = true
        };

        NavigationPage.SetHasNavigationBar(page, false);

        void OnPopped(object? sender, NavigationEventArgs args)
        {
            if (args.Page != page)
            {
                return;
            }

            completion.TrySetResult(new DialogResult(confirmOnBackNavigation ? DialogChoice.Positive : DialogChoice.Dismissed));
        }

        void OnSystemBack(object? sender, RoutedEventArgs args)
        {
            if (modal && navigationPage.CurrentPage == page)
            {
                args.Handled = true;
            }
        }

        Task OnNavigating(NavigatingFromEventArgs args)
        {
            // Avalonia's edge swipe calls PopAsync. Allow popping once the view model has closed the dialog.
            if (modal && !completion.Task.IsCompleted && args.NavigationType is NavigationType.Pop or NavigationType.PopToRoot)
            {
                args.Cancel = true;
            }

            return Task.CompletedTask;
        }

        void OnKeyDown(object? sender, KeyEventArgs args)
        {
            if (args.Key != Key.Escape || navigationPage.CurrentPage != page)
            {
                return;
            }

            args.Handled = true;
            if (!modal)
            {
                completion.TrySetResult(default);
            }
        }

        navigationPage.Popped += OnPopped;
        page.KeyDown += OnKeyDown;
        page.PageNavigationSystemBackButtonPressed += OnSystemBack;
        page.Navigating += OnNavigating;

        // A NavigationPage can be hosted without a PageNavigationHost forwarding system Back.
        var host = modal ? TopLevel.GetTopLevel(navigationPage) : null;
        if (host is not null)
        {
            host.BackRequested += OnSystemBack;
        }

        try
        {
            await navigationPage.PushAsync(page);
            if (!navigationPage.NavigationStack.Contains(page))
            {
                return default;
            }

            page.Focus();
            var result = await completion.Task;
            await DismissAsync(page);
            return result;
        }
        finally
        {
            navigationPage.Popped -= OnPopped;
            page.KeyDown -= OnKeyDown;
            page.PageNavigationSystemBackButtonPressed -= OnSystemBack;
            page.Navigating -= OnNavigating;
            if (host is not null)
            {
                host.BackRequested -= OnSystemBack;
            }
        }
    }

    private async Task DismissAsync(Page page)
    {
        // Navigation ignores pop and remove requests while a transition is in progress.
        while (navigationPage.IsNavigating && navigationPage.NavigationStack.Contains(page))
        {
            var transitionEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            void OnNavigationChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
            {
                if (args.Property == NavigationPage.IsNavigatingProperty && !navigationPage.IsNavigating)
                {
                    transitionEnded.TrySetResult();
                }
            }

            navigationPage.PropertyChanged += OnNavigationChanged;
            try
            {
                await transitionEnded.Task;
            }
            finally
            {
                navigationPage.PropertyChanged -= OnNavigationChanged;
            }
        }

        if (navigationPage.CurrentPage == page && navigationPage.CanGoBack)
        {
            await navigationPage.PopAsync();
        }
        else if (navigationPage.NavigationStack.Contains(page))
        {
            navigationPage.RemovePage(page);
        }
    }
}
