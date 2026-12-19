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
/// Shows Avalonia dialogs in a centered drawer sheet, an owned window, or a full-screen page.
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
/// Modal drawer sheets and full-screen pages stay open on outside presses, Back navigation, and Escape.
/// Desktop windows dismiss on Escape or when the user closes the window.
/// The positive button on a standard dialog is the default action for Enter.
/// </remarks>
public class DialogService(NavigationPage navigationPage, DrawerSheet dialogSheet, bool confirmOnBackNavigation) : IDialogService
{
    private readonly DialogPresentation presentation;

    /// <summary>Creates a dialog service with the specified presentation for standard dialogs.</summary>
    /// <param name="navigationPage">The shell's navigation page, attached to the dialog's owner on desktop.</param>
    /// <param name="dialogSheet">The shell's drawer sheet reserved for dialogs.</param>
    /// <param name="confirmOnBackNavigation">Whether Back confirms explicit full-screen dialogs.</param>
    /// <param name="presentation">The host to use for standard dialogs.</param>
    public DialogService(NavigationPage navigationPage, DrawerSheet dialogSheet, bool confirmOnBackNavigation,
        DialogPresentation presentation)
        : this(navigationPage, dialogSheet, confirmOnBackNavigation)
    {
        if (presentation is not (DialogPresentation.DrawerSheet or DialogPresentation.Platform))
            throw new ArgumentOutOfRangeException(nameof(presentation));
        this.presentation = presentation;
    }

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

        return await ShowViewAsync(dialog, view, modal, dialog);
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

        return await ShowViewAsync(viewModel, (UserControl)(object)new TView(), modal);
    }

    private async Task<DialogResult> ShowViewAsync(
        IDialogViewModel viewModel, UserControl view, bool modal, BuiltInDialog? dialog = null)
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

            if (dialog is null)
                return await ShowPageAsync(view, completion, modal);

            if (presentation == DialogPresentation.DrawerSheet)
                return await ShowSheetAsync(view, completion, modal, dialog);

            return TopLevel.GetTopLevel(navigationPage) switch
            {
                Window owner => await ShowWindowAsync(owner, view, completion, modal, dialog),
                not null => await ShowPageAsync(view, completion, modal, dialog),
                _ => dialog.GetDismissedResult()
            };
        }
        finally
        {
            viewModel.CloseRequested -= OnCloseRequested;
            if (bodyViewModel is not null)
                bodyViewModel.CloseRequested -= OnBodyCloseRequested;
        }
    }

    private static async Task<DialogResult> ShowWindowAsync(
        Window owner, UserControl view, TaskCompletionSource<DialogResult> completion, bool modal, BuiltInDialog dialog)
    {
        var window = new DialogWindow { Title = dialog.Title, Content = view };
        window.Closed += (_, _) => completion.TrySetResult(dialog.GetDismissedResult());
        window.KeyDown += (_, args) =>
        {
            if (args.Key != Key.Escape)
                return;

            args.Handled = true;
            completion.TrySetResult(dialog.GetDismissedResult());
        };

        Task? modalLifetime = null;
        if (modal)
            modalLifetime = window.ShowDialog(owner);
        else
            window.Show(owner);

        var result = await completion.Task;
        if (window.IsVisible)
            window.Close();
        if (modalLifetime is not null)
            await modalLifetime;
        return result;
    }

    private async Task<DialogResult> ShowSheetAsync(
        UserControl view, TaskCompletionSource<DialogResult> completion, bool modal, BuiltInDialog dialog)
    {
        if (!dialogSheet.IsAttachedToVisualTree() || dialogSheet.SheetContent is not null || dialogSheet.IsExpanded)
        {
            return GetDismissedResult();
        }

        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        DialogResult GetDismissedResult() => dialog.GetDismissedResult();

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
            dialogSheet.SheetHorizontalAlignment = HorizontalAlignment.Center;
            dialogSheet.SheetVerticalAlignment = VerticalAlignment.Center;
            dialogSheet.Placement = Dock.Top;
            dialogSheet.Fade = true;
            dialogSheet.IsModal = modal;
            dialogSheet.Classes.Add("dialog-surface");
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
            dialogSheet.Classes.Remove("dialog-surface");
        }
    }

    private async Task<DialogResult> ShowPageAsync(
        UserControl view, TaskCompletionSource<DialogResult> completion, bool modal, BuiltInDialog? dialog = null)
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

            completion.TrySetResult(dialog?.GetDismissedResult()
                ?? new DialogResult(confirmOnBackNavigation ? DialogChoice.Positive : DialogChoice.Dismissed));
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
                completion.TrySetResult(dialog?.GetDismissedResult() ?? default);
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
                return dialog?.GetDismissedResult() ?? default;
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
