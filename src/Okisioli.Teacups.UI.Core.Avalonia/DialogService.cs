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
/// Dismissing the sheet returns false. Modal dialogs stay open on outside presses,
/// Back navigation, and Escape. Use the view model to request closure.
/// Set <see cref="Button.IsDefault"/> on the view's confirmation button
/// to enable Enter.
/// </remarks>
public class DialogService(NavigationPage navigationPage, DrawerSheet dialogSheet, bool confirmOnBackNavigation) : IDialogService
{
    /// <inheritdoc />
    public async Task<bool> ShowDialogAsync<TViewModel, TView>(
        TViewModel viewModel, bool fullScreen = false, bool? modal = null)
        where TViewModel : IDialogViewModel
        where TView : class, new()
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (!typeof(UserControl).IsAssignableFrom(typeof(TView)))
        {
            throw new ArgumentException("The dialog view type must derive from Avalonia.Controls.UserControl.", nameof(TView));
        }

        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var view = (UserControl)(object)new TView();
        void OnCloseRequested(object? sender, DialogResultEventArgs args) => completion.TrySetResult(args.Result);

        viewModel.CloseRequested += OnCloseRequested;
        try
        {
            view.DataContext = viewModel;
            var isModal = modal ?? false;
            return fullScreen
                ? await ShowPageAsync(view, completion, isModal)
                : await ShowSheetAsync(view, completion, isModal);
        }
        finally
        {
            viewModel.CloseRequested -= OnCloseRequested;
        }
    }

    private async Task<bool> ShowSheetAsync(UserControl view, TaskCompletionSource<bool> completion, bool modal)
    {
        if (!dialogSheet.IsAttachedToVisualTree() || dialogSheet.SheetContent is not null || dialogSheet.IsExpanded)
        {
            return false;
        }

        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnSheetChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
        {
            if (args.Property == DrawerSheet.IsExpandedProperty && !dialogSheet.IsExpanded)
            {
                completion.TrySetResult(false);
            }
        }

        void OnSheetClosed(object? sender, EventArgs args) => closed.TrySetResult();

        void OnSheetDetached(object? sender, VisualTreeAttachmentEventArgs args)
        {
            completion.TrySetResult(false);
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
        }
    }

    private async Task<bool> ShowPageAsync(UserControl view, TaskCompletionSource<bool> completion, bool modal)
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

            completion.TrySetResult(confirmOnBackNavigation);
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
                completion.TrySetResult(false);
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
                return false;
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
