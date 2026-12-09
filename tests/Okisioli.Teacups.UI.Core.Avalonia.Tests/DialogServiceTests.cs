using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Xunit;

namespace Okisioli.Teacups.UI.Core.Avalonia.Tests;

[Collection(nameof(AvaloniaUiTests))]
public sealed class DialogServiceTests(AvaloniaUiThread uiThread)
{
    [Theory]
    [InlineData(DialogChoice.Positive, false, null)]
    [InlineData(DialogChoice.Positive, true, "")]
    [InlineData(DialogChoice.Negative, true, "Edited")]
    [InlineData(DialogChoice.Neutral, true, "Edited")]
    [InlineData(DialogChoice.Dismissed, true, "Edited")]
    public Task ShowDialogAsync_BuiltInDialog_ReturnsChoiceAndFinalInput(
        DialogChoice choice, bool withInput, string? finalText)
    {
        return uiThread.RunAsync(async () =>
        {
            var root = new RootView { MainContent = new UserControl() };
            root.DialogSheet.CloseTransition = null;
            var window = new Window { Content = root, ShowInTaskbar = false };
            try
            {
                window.Show();
                IDialogService service = new DialogService(
                    root.DialogNavigationPage, root.DialogSheet, confirmOnBackNavigation: false);
                Action<DialogBuilder>? configure = withInput
                    ? dialog => dialog.WithInput("Original").Positive("Rename").Negative("Cancel").Neutral("Skip")
                    : null;
                var result = choice == DialogChoice.Dismissed
                    ? service.ShowDialogAsync("Rename", "Enter a name.", configure, modal: false)
                    : service.ShowDialogAsync("Rename", "Enter a name.", configure);

                Assert.Equal(choice != DialogChoice.Dismissed, root.DialogSheet.IsModal);
                var surface = root.DialogSheet.FindControl<ContentPresenter>("SheetContentPresenter")!;
                Assert.NotNull(surface.Background);
                Assert.NotNull(surface.BorderBrush);
                Assert.Equal(new Thickness(1), surface.BorderThickness);
                Assert.NotEqual(default, surface.BoxShadow);
                Assert.Equal(new CornerRadius(5), surface.CornerRadius);
                Assert.Equal(surface.CornerRadius, Assert.IsType<Border>(surface.Content).CornerRadius);
                var view = Assert.IsAssignableFrom<UserControl>(root.DialogSheet.SheetContent);
                var body = Assert.IsType<StackPanel>(view.Content);
                var message = Assert.Single(body.Children.OfType<ScrollViewer>());
                Assert.Equal("Enter a name.", Assert.IsType<TextBlock>(message.Content).Text);
                var input = Assert.Single(body.Children.OfType<TextBox>());
                Assert.Equal(withInput, input.IsVisible);
                if (withInput)
                {
                    window.UpdateLayout();
                    await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                    Assert.Equal("Original", input.Text);
                    Assert.Equal("Original", input.SelectedText);
                    input.SetCurrentValue(TextBox.TextProperty, finalText);
                }

                var actions = Assert.Single(body.Children.OfType<WrapPanel>());
                var buttons = actions.Children.OfType<Button>().Where(button => button.IsVisible).ToArray();
                Assert.Equal(withInput ? 3 : 1, buttons.Length);
                if (choice == DialogChoice.Dismissed)
                {
                    window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                }
                else
                {
                    window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                    Assert.True(root.DialogSheet.IsExpanded);
                    var label = choice switch
                    {
                        DialogChoice.Negative => "Cancel",
                        DialogChoice.Neutral => "Skip",
                        _ => withInput ? "Rename" : "OK"
                    };
                    var button = Assert.Single(buttons, button => Equals(button.Content, label));
                    Assert.Equal(choice == DialogChoice.Positive, button.IsDefault);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }

                Assert.Equal(new DialogResult(choice, finalText), await result.WaitAsync(AvaloniaUiThread.Timeout));
                Assert.Null(root.DialogSheet.SheetContent);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public Task ShowDialogAsync_ReusedRootViewService_DefaultsToCenteredAfterFullScreen()
    {
        return uiThread.RunAsync(async () =>
        {
            var appView = new DrawerSheet();
            var root = new RootView { MainContent = appView };
            root.DialogSheet.CloseTransition = null;
            root.DialogNavigationPage.PageTransition = null;
            var window = new Window { Content = root, ShowInTaskbar = false };
            try
            {
                window.Show();
                var appPage = root.DialogNavigationPage.CurrentPage;
                Assert.NotNull(appPage);
                Assert.True(appPage.IsVisualAncestorOf(appView));

                IDialogService service = new DialogService(
                    root.DialogNavigationPage, root.DialogSheet, confirmOnBackNavigation: false);
                var fullScreenModel = new TestViewModel();
                var result = service.ShowDialogAsync<TestViewModel, UserControl>(fullScreenModel, fullScreen: true);

                Assert.False(root.DialogSheet.IsExpanded);
                var dialogPage = Assert.IsType<ContentPage>(root.DialogNavigationPage.CurrentPage);
                Assert.NotSame(appPage, dialogPage);
                var dialogView = Assert.IsType<UserControl>(dialogPage.Content);
                Assert.Same(fullScreenModel, dialogView.DataContext);
                fullScreenModel.RequestClose(true);
                fullScreenModel.RequestClose(false);

                Assert.True(await result.WaitAsync(AvaloniaUiThread.Timeout));
                Assert.Same(appPage, root.DialogNavigationPage.CurrentPage);
                Assert.False(fullScreenModel.HasCloseSubscribers);

                var centeredModel = new TestViewModel();
                var centeredResult = service.ShowDialogAsync<TestViewModel, AlternateDialogView>(centeredModel);
                Assert.True(root.DialogSheet.IsExpanded);
                Assert.Same(centeredModel, Assert.IsType<AlternateDialogView>(root.DialogSheet.SheetContent).DataContext);
                window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                Assert.False(await centeredResult.WaitAsync(AvaloniaUiThread.Timeout));
                Assert.False(root.DialogSheet.IsExpanded);
                Assert.Same(appPage, root.DialogNavigationPage.CurrentPage);
                Assert.False(centeredModel.HasCloseSubscribers);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(true, true)]
    public Task ShowDialogAsync_OutsideTouch_DismissesOnlyNonModalSheet(bool? modal, bool staysOpen)
    {
        return uiThread.RunAsync(async () =>
        {
            var root = new RootView { MainContent = new UserControl() };
            root.DialogSheet.CloseTransition = null;
            var window = new Window { Content = root, ShowInTaskbar = false };
            try
            {
                window.Show();
                IDialogService service = new DialogService(
                    root.DialogNavigationPage, root.DialogSheet, confirmOnBackNavigation: false);
                var viewModel = new TestViewModel();
                var result = service.ShowDialogAsync<TestViewModel, UserControl>(viewModel, modal: modal);

                Assert.Equal(staysOpen, root.DialogSheet.IsModal);
                var touch = new Pointer(1, PointerType.Touch, true);
                var press = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other);
                root.RaiseEvent(new PointerPressedEventArgs(root, touch, window, default, 0, press, KeyModifiers.None));

                Assert.Equal(staysOpen, root.DialogSheet.IsExpanded);
                if (staysOpen)
                {
                    Assert.False(result.IsCompleted);
                    viewModel.RequestClose(true);
                }

                Assert.Equal(staysOpen, await result.WaitAsync(AvaloniaUiThread.Timeout));
                Assert.False(root.DialogSheet.IsExpanded);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public Task ShowDialogAsync_InvalidViewType_RejectsViewWithoutSubscribing()
    {
        return uiThread.RunAsync(async () =>
        {
            IDialogService service = new DialogService(new NavigationPage(), new DrawerSheet(), confirmOnBackNavigation: false);
            var viewModel = new TestViewModel();
            var error = await Assert.ThrowsAsync<ArgumentException>(() =>
                service.ShowDialogAsync<TestViewModel, object>(viewModel));
            Assert.Equal("TView", error.ParamName);
            Assert.False(viewModel.HasCloseSubscribers);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ShowDialogAsync_DefaultPresentation_ShowsCenteredSheetAndReturnsResult(bool confirm)
    {
        return uiThread.RunAsync(async () =>
        {
            var page = new ContentPage();
            var navigation = new NavigationPage { Content = page };
            var sheet = new DrawerSheet { Content = navigation, CloseTransition = null };
            var window = new Window { Content = sheet, ShowInTaskbar = false };
            try
            {
                window.Show();
                Assert.False(sheet.Fade);
                var service = new DialogService(navigation, sheet, confirmOnBackNavigation: true);
                var viewModel = new TestViewModel();
                var result = service.ShowDialogAsync<TestViewModel, UserControl>(viewModel);

                Assert.True(sheet.IsExpanded);
                Assert.Equal(HorizontalAlignment.Center, sheet.SheetHorizontalAlignment);
                Assert.Equal(VerticalAlignment.Center, sheet.SheetVerticalAlignment);
                Assert.Equal(Dock.Top, sheet.Placement);
                Assert.True(sheet.Fade);
                Assert.Same(page, navigation.CurrentPage);
                var view = Assert.IsType<UserControl>(sheet.SheetContent);
                Assert.Same(viewModel, view.DataContext);
                if (confirm)
                {
                    viewModel.RequestClose(true);
                }
                else
                {
                    window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                }

                Assert.Equal(confirm, await result.WaitAsync(AvaloniaUiThread.Timeout));
                Assert.False(sheet.IsExpanded);
                Assert.Null(sheet.SheetContent);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Escape_NestedSheetsOpen_DismissesLastOpenedFirst(bool outerOpenedLast)
    {
        return uiThread.RunAsync(() =>
        {
            var inner = new DrawerSheet { SheetContent = "Inner", CloseTransition = null };
            var outer = new DrawerSheet { Content = inner, SheetContent = "Outer", CloseTransition = null };
            var window = new Window { Content = outer, ShowInTaskbar = false };
            try
            {
                window.Show();
                var first = outerOpenedLast ? inner : outer;
                var second = outerOpenedLast ? outer : inner;
                first.IsExpanded = true;
                second.IsExpanded = true;

                window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                Assert.True(first.IsExpanded);
                Assert.False(second.IsExpanded);

                window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                Assert.False(first.IsExpanded);
            }
            finally
            {
                window.Close();
            }

            return Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ShowDialogAsync_CompletedFromView_RestoresPreviousPageAndReturnsResult(bool confirm)
    {
        return uiThread.RunAsync(() => CheckDialogAsync(
            confirmOnBackNavigation: !confirm,
            expectedResult: confirm,
            (_, viewModel) =>
            {
                viewModel.RequestClose(confirm);
                return Task.CompletedTask;
            }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ShowDialogAsync_BackNavigation_RestoresPreviousPageAndReturnsConfiguredResult(bool confirm)
    {
        return uiThread.RunAsync(() => CheckDialogAsync(confirm, confirm, async (navigation, _) =>
        {
            var dialogPage = navigation.CurrentPage;
            Assert.Same(dialogPage, await navigation.PopAsync());
        }));
    }

    [Fact]
    public Task ShowDialogAsync_ModalFullScreen_BlocksBackUntilViewModelCloses()
    {
        return uiThread.RunAsync(() => CheckDialogAsync(
            confirmOnBackNavigation: false, expectedResult: true, async (navigation, viewModel) =>
            {
                var dialogPage = navigation.CurrentPage!;
                var systemBack = new RoutedEventArgs(Page.PageNavigationSystemBackButtonPressedEvent);
                dialogPage.RaiseEvent(systemBack);
                Assert.True(systemBack.Handled);

                var hostBack = new RoutedEventArgs(TopLevel.BackRequestedEvent);
                TopLevel.GetTopLevel(navigation)!.RaiseEvent(hostBack);
                Assert.True(hostBack.Handled);

                // The NavigationPage edge swipe attempts this same pop.
                Assert.Null(await navigation.PopAsync());
                Assert.Same(dialogPage, navigation.CurrentPage);

                viewModel.RequestClose(true);
            }, modal: true));
    }

    private static async Task CheckDialogAsync(
        bool confirmOnBackNavigation, bool expectedResult,
        Func<NavigationPage, TestViewModel, Task> dismiss, bool? modal = null)
    {
        var previousPage = new ContentPage();
        var navigation = new NavigationPage { PageTransition = null };
        var sheet = new DrawerSheet { Content = navigation };
        var window = new Window { Content = sheet, ShowInTaskbar = false };
        try
        {
            window.Show();
            await navigation.PushAsync(previousPage).WaitAsync(AvaloniaUiThread.Timeout);

            var service = new DialogService(navigation, sheet, confirmOnBackNavigation);
            var viewModel = new TestViewModel();
            var result = service.ShowDialogAsync<TestViewModel, UserControl>(viewModel, fullScreen: true, modal: modal);

            var page = Assert.IsType<ContentPage>(navigation.CurrentPage);
            Assert.False(sheet.IsExpanded);
            Assert.NotSame(previousPage, page);
            var view = Assert.IsType<UserControl>(page.Content);
            Assert.Same(viewModel, view.DataContext);
            Assert.False(result.IsCompleted);

            await dismiss(navigation, viewModel).WaitAsync(AvaloniaUiThread.Timeout);
            Assert.Equal(expectedResult, await result.WaitAsync(AvaloniaUiThread.Timeout));
            Assert.False(viewModel.HasCloseSubscribers);
            Assert.Same(previousPage, navigation.CurrentPage);
            Assert.Same(previousPage, Assert.Single(navigation.NavigationStack));
        }
        finally
        {
            window.Close();
        }
    }

    private sealed class TestViewModel : IDialogViewModel
    {
        public event EventHandler<DialogResultEventArgs>? CloseRequested;

        public bool HasCloseSubscribers => CloseRequested is not null;

        public void RequestClose(bool result) => CloseRequested?.Invoke(this, new DialogResultEventArgs(result));
    }

    private sealed class AlternateDialogView : UserControl
    {
        public AlternateDialogView() { }
    }
}
