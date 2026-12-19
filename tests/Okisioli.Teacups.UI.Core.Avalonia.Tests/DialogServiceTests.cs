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
    [InlineData(DialogChoice.Confirm, false, null)]
    [InlineData(DialogChoice.Confirm, true, "")]
    [InlineData(DialogChoice.Cancel, true, "Edited")]
    [InlineData(DialogChoice.Alternative, true, "Edited")]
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
                    root.DialogNavigationPage, root.DialogSheet);
                void Configure(DialogBuilder dialog)
                {
                    dialog.Message("Enter a name.");
                    if (withInput)
                        dialog.WithInput("Original").Confirm("Rename").Cancel("Cancel").Alternative("Skip");
                }
                var result = choice == DialogChoice.Dismissed
                    ? service.ShowDialogAsync("Rename", Configure, modal: false)
                    : service.ShowDialogAsync("Rename", Configure);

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
                if (withInput)
                {
                    var confirm = Assert.Single(buttons, button => Equals(button.Tag, DialogChoice.Confirm));
                    var inputRight = input.TranslatePoint(new Point(input.Bounds.Width, 0), view);
                    var buttonRight = confirm.TranslatePoint(new Point(confirm.Bounds.Width, 0), view);
                    Assert.Equal(Assert.IsType<Point>(inputRight).X, Assert.IsType<Point>(buttonRight).X, precision: 3);
                }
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
                        DialogChoice.Cancel => "Cancel",
                        DialogChoice.Alternative => "Skip",
                        _ => withInput ? "Rename" : "OK"
                    };
                    var button = Assert.Single(buttons, button => Equals(button.Content, label));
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

    [Theory]
    [InlineData(true, DialogChoice.Confirm)]
    [InlineData(true, DialogChoice.Dismissed)]
    [InlineData(false, DialogChoice.Dismissed)]
    public Task ShowDialogAsync_PlatformWindow_ReturnsResultAndClosesOwnedWindow(bool modal, DialogChoice choice)
    {
        return uiThread.RunAsync(async () =>
        {
            var root = new RootView { MainContent = new UserControl() };
            var owner = new Window { Content = root, ShowInTaskbar = false };
            try
            {
                owner.Show();
                IDialogService service = new DialogService(
                    root.DialogNavigationPage, root.DialogSheet, DialogPresentation.Platform);
                var result = service.ShowDialogAsync("Rename", dialog => dialog.WithInput("Original"), modal);

                var dialogWindow = Assert.Single(owner.OwnedWindows);
                Assert.Same(owner, dialogWindow.Owner);
                Assert.Equal("Rename", dialogWindow.Title);
                Assert.False(root.DialogSheet.IsExpanded);
                Assert.False(result.IsCompleted);

                var view = Assert.IsAssignableFrom<UserControl>(dialogWindow.Content);
                var body = Assert.IsType<StackPanel>(view.Content);
                var input = Assert.Single(body.Children.OfType<TextBox>());
                input.SetCurrentValue(TextBox.TextProperty, "Edited");
                if (modal)
                {
                    Assert.True(RaiseKey(dialogWindow, Key.Escape).Handled);
                    Assert.True(dialogWindow.IsVisible);
                    Assert.False(result.IsCompleted);
                }

                if (choice == DialogChoice.Confirm)
                {
                    Assert.True(RaiseKey(input, Key.Enter).Handled);
                }
                else if (modal)
                {
                    dialogWindow.Close();
                }
                else
                {
                    dialogWindow.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                }

                Assert.Equal(new DialogResult(choice, "Edited"), await result.WaitAsync(AvaloniaUiThread.Timeout));
                Assert.Empty(owner.OwnedWindows);
            }
            finally
            {
                owner.Close();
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
                    root.DialogNavigationPage, root.DialogSheet);
                var fullScreenModel = new TestViewModel();
                var result = service.ShowFullScreenDialogAsync<TestViewModel, UserControl>(fullScreenModel);

                Assert.False(root.DialogSheet.IsExpanded);
                var dialogPage = Assert.IsType<ContentPage>(root.DialogNavigationPage.CurrentPage);
                Assert.NotSame(appPage, dialogPage);
                var dialogView = Assert.IsType<UserControl>(dialogPage.Content);
                Assert.Same(fullScreenModel, dialogView.DataContext);
                fullScreenModel.RequestClose(true);
                fullScreenModel.RequestClose(false);

                Assert.Equal(DialogChoice.Confirm, (await result.WaitAsync(AvaloniaUiThread.Timeout)).Choice);
                Assert.Same(appPage, root.DialogNavigationPage.CurrentPage);
                Assert.False(fullScreenModel.HasCloseSubscribers);

                var centeredModel = new TestViewModel();
                var centeredResult = service.ShowDialogAsync("Dialog", dialog => dialog.View<TestViewModel, AlternateDialogView>(centeredModel), modal: false);
                Assert.True(root.DialogSheet.IsExpanded);
                Assert.Same(centeredModel, GetBody<AlternateDialogView>(root.DialogSheet).DataContext);
                window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                Assert.Equal(DialogChoice.Dismissed, (await centeredResult.WaitAsync(AvaloniaUiThread.Timeout)).Choice);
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
    [InlineData(false, false)]
    [InlineData(true, true)]
    public Task ShowDialogAsync_OutsideTouch_DismissesOnlyNonModalSheet(bool modal, bool staysOpen)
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
                    root.DialogNavigationPage, root.DialogSheet);
                var viewModel = new TestViewModel();
                var result = service.ShowDialogAsync("Dialog", dialog => dialog.View<TestViewModel, UserControl>(viewModel), modal);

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

                Assert.Equal(staysOpen ? DialogChoice.Confirm : DialogChoice.Dismissed, (await result.WaitAsync(AvaloniaUiThread.Timeout)).Choice);
                Assert.False(root.DialogSheet.IsExpanded);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public Task ShowDialogAsync_OptionalActionsWithoutConfirm_RejectsConfiguration()
    {
        return uiThread.RunAsync(async () =>
        {
            var service = new DialogService(new NavigationPage(), new DrawerSheet());
            var error = await Assert.ThrowsAsync<ArgumentException>(() =>
                service.ShowDialogAsync("Dialog", dialog => dialog.Cancel("Cancel").Alternative("Later")));
            Assert.Equal("configure", error.ParamName);
        });
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public Task ShowDialogAsync_DrawerEnter_RespectsPerDialogSetting(bool enterToConfirm, bool fromCancel)
    {
        return uiThread.RunAsync(async () =>
        {
            var root = new RootView { MainContent = new UserControl() };
            root.DialogSheet.CloseTransition = null;
            var window = new Window { Content = root, ShowInTaskbar = false };
            try
            {
                window.Show();
                var service = new DialogService(root.DialogNavigationPage, root.DialogSheet);
                var viewModel = new TestViewModel();
                var result = service.ShowDialogAsync("Dialog", dialog =>
                {
                    dialog.View<TestViewModel, AlternateDialogView>(viewModel).Confirm("Apply").Cancel("Cancel");
                    dialog.EnterToConfirm = enterToConfirm;
                });

                window.UpdateLayout();
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                var body = GetBody<AlternateDialogView>(root.DialogSheet);
                var view = Assert.IsType<BuiltInDialogView>(root.DialogSheet.SheetContent);
                var source = fromCancel
                    ? Assert.Single(view.GetVisualDescendants().OfType<Button>(), button => Equals(button.Tag, DialogChoice.Cancel))
                    : (InputElement)body;
                Assert.Equal(enterToConfirm, RaiseKey(source, Key.Enter).Handled);
                if (!enterToConfirm)
                {
                    Assert.False(result.IsCompleted);
                    var confirm = Assert.Single(view.GetVisualDescendants().OfType<Button>(),
                        button => Equals(button.Tag, DialogChoice.Confirm));
                    confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }

                Assert.Equal(DialogChoice.Confirm, (await result.WaitAsync(AvaloniaUiThread.Timeout)).Choice);
                Assert.Null(root.DialogSheet.SheetContent);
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
    public Task ShowDialogAsync_DrawerBack_OnlyDismissesNonModalDialog(bool modal)
    {
        return uiThread.RunAsync(async () =>
        {
            var navigation = new NavigationPage { Content = new ContentPage(), PageTransition = null };
            var sheet = new DrawerSheet { Content = navigation, CloseTransition = null };
            var window = new Window { Content = sheet, ShowInTaskbar = false };
            try
            {
                window.Show();
                var appPage = new ContentPage();
                await navigation.PushAsync(appPage);
                var service = new DialogService(navigation, sheet);
                var result = service.ShowDialogAsync("Dialog", modal: modal);
                var back = new RoutedEventArgs(TopLevel.BackRequestedEvent);
                window.RaiseEvent(back);
                Assert.True(back.Handled);
                Assert.Null(await navigation.PopAsync());
                if (modal)
                {
                    Assert.True(sheet.IsExpanded);
                    Assert.False(result.IsCompleted);
                    Assert.True(RaiseKey(Assert.IsType<BuiltInDialogView>(sheet.SheetContent), Key.Enter).Handled);
                }

                Assert.Equal(modal ? DialogChoice.Confirm : DialogChoice.Dismissed,
                    (await result.WaitAsync(AvaloniaUiThread.Timeout)).Choice);
                Assert.Same(appPage, navigation.CurrentPage);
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
            IDialogService service = new DialogService(new NavigationPage(), new DrawerSheet());
            var viewModel = new TestViewModel();
            var error = await Assert.ThrowsAsync<ArgumentException>(() =>
                service.ShowDialogAsync("Dialog", dialog => dialog.View<TestViewModel, object>(viewModel)));
            Assert.Equal("configure", error.ParamName);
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
                var service = new DialogService(navigation, sheet);
                var viewModel = new TestViewModel();
                var result = service.ShowDialogAsync("Dialog",
                    dialog => dialog.Message("Custom body").View<TestViewModel, UserControl>(viewModel), modal: false);

                Assert.True(sheet.IsExpanded);
                Assert.Equal(HorizontalAlignment.Center, sheet.SheetHorizontalAlignment);
                Assert.Equal(VerticalAlignment.Center, sheet.SheetVerticalAlignment);
                Assert.Equal(Dock.Top, sheet.Placement);
                Assert.True(sheet.Fade);
                Assert.Same(page, navigation.CurrentPage);
                var shell = Assert.IsAssignableFrom<UserControl>(sheet.SheetContent);
                var content = Assert.IsType<StackPanel>(shell.Content);
                var message = Assert.Single(content.Children.OfType<ScrollViewer>());
                var bodyHost = shell.FindControl<ContentControl>("BodyHost")!;
                var actions = Assert.Single(content.Children.OfType<WrapPanel>());
                Assert.Equal("Custom body", Assert.IsType<TextBlock>(message.Content).Text);
                Assert.True(content.Children.IndexOf(message) < content.Children.IndexOf(bodyHost));
                Assert.True(content.Children.IndexOf(bodyHost) < content.Children.IndexOf(actions));
                Assert.Same(viewModel, Assert.IsType<UserControl>(bodyHost.Content).DataContext);
                if (confirm)
                {
                    var ok = Assert.Single(actions.Children.OfType<Button>(), button => button.IsVisible);
                    Assert.Equal("OK", ok.Content);
                    Assert.True(RaiseKey(shell, Key.Enter).Handled);
                }
                else
                {
                    window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                }

                Assert.Equal(confirm ? DialogChoice.Confirm : DialogChoice.Dismissed, (await result.WaitAsync(AvaloniaUiThread.Timeout)).Choice);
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
    public Task ShowFullScreenDialogAsync_CompletedFromView_ReturnsRequestedResult(bool confirm)
    {
        return uiThread.RunAsync(() => CheckDialogAsync(
            expectedResult: confirm ? DialogChoice.Confirm : DialogChoice.Cancel,
            (_, viewModel) =>
            {
                viewModel.RequestClose(confirm);
                return Task.CompletedTask;
            }));
    }

    [Theory]
    [InlineData("Escape")]
    [InlineData("System Back")]
    [InlineData("Edge swipe")]
    public Task ShowFullScreenDialogAsync_BackInput_DismissesAndRestoresPreviousPage(string input)
    {
        return uiThread.RunAsync(() => CheckDialogAsync(DialogChoice.Dismissed, async (navigation, _) =>
        {
            var page = Assert.IsType<ContentPage>(navigation.CurrentPage);
            Assert.False(RaiseKey(Assert.IsType<UserControl>(page.Content), Key.Enter).Handled);
            if (input == "Escape")
            {
                Assert.True(RaiseKey(page, Key.Escape).Handled);
            }
            else if (input == "System Back")
            {
                var hostBack = new RoutedEventArgs(TopLevel.BackRequestedEvent);
                TopLevel.GetTopLevel(navigation)!.RaiseEvent(hostBack);
                Assert.True(hostBack.Handled);
            }
            else
            {
                // The NavigationPage edge swipe attempts this pop.
                Assert.Null(await navigation.PopAsync());
            }
        }));
    }

    private static async Task CheckDialogAsync(
        DialogChoice expectedResult, Func<NavigationPage, TestViewModel, Task> dismiss)
    {
        var previousPage = new ContentPage();
        var navigation = new NavigationPage { PageTransition = null };
        var sheet = new DrawerSheet { Content = navigation };
        var window = new Window { Content = sheet, ShowInTaskbar = false };
        try
        {
            window.Show();
            await navigation.PushAsync(previousPage).WaitAsync(AvaloniaUiThread.Timeout);

            var service = new DialogService(navigation, sheet);
            var viewModel = new TestViewModel();
            var result = service.ShowFullScreenDialogAsync<TestViewModel, UserControl>(viewModel);

            var page = Assert.IsType<ContentPage>(navigation.CurrentPage);
            Assert.False(sheet.IsExpanded);
            Assert.NotSame(previousPage, page);
            var view = Assert.IsType<UserControl>(page.Content);
            Assert.Same(viewModel, view.DataContext);
            Assert.False(result.IsCompleted);

            await dismiss(navigation, viewModel).WaitAsync(AvaloniaUiThread.Timeout);
            Assert.Equal(expectedResult, (await result.WaitAsync(AvaloniaUiThread.Timeout)).Choice);
            Assert.False(viewModel.HasCloseSubscribers);
            Assert.Same(previousPage, navigation.CurrentPage);
            Assert.Same(previousPage, Assert.Single(navigation.NavigationStack));
        }
        finally
        {
            window.Close();
        }
    }

    private static KeyEventArgs RaiseKey(InputElement source, Key key)
    {
        var args = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key };
        source.RaiseEvent(args);
        return args;
    }

    private static TView GetBody<TView>(DrawerSheet sheet) where TView : UserControl
    {
        var shell = Assert.IsAssignableFrom<UserControl>(sheet.SheetContent);
        return Assert.IsType<TView>(shell.FindControl<ContentControl>("BodyHost")!.Content);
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
