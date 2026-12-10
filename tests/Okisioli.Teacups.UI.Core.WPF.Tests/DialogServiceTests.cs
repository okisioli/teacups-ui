using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Xunit;

namespace Okisioli.Teacups.UI.Core.WPF.Tests;

public sealed class DialogServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    [Theory]
    [InlineData(DialogChoice.Positive, false, null)]
    [InlineData(DialogChoice.Positive, true, "")]
    [InlineData(DialogChoice.Negative, true, "Edited")]
    [InlineData(DialogChoice.Neutral, true, "Edited")]
    [InlineData(DialogChoice.Dismissed, true, "Edited")]
    public Task ShowDialogAsync_BuiltInDialog_ReturnsChoiceAndFinalInput(
        DialogChoice choice, bool withInput, string? finalText)
    {
        return RunOnDispatcherAsync(async dispatcher =>
        {
            IDialogService service = new DialogService(dispatcher);
            void Configure(DialogBuilder dialog)
            {
                dialog.Message("Enter a name.");
                if (withInput)
                    dialog.WithInput("Original").Positive("Rename").Negative("Cancel").Neutral("Skip");
            }
            var result = choice == DialogChoice.Dismissed
                ? service.ShowDialogAsync("Rename", Configure, modal: false)
                : service.ShowDialogAsync("Rename", Configure);

            await dispatcher.InvokeAsync(() =>
            {
                var window = Assert.Single(PresentationSource.CurrentSources.OfType<HwndSource>()
                    .Select(source => source.RootVisual).OfType<Window>(), window => window.Title == "Rename");
                try
                {
                    Assert.Equal(choice != DialogChoice.Dismissed, ComponentDispatcher.IsThreadModal);
                    var view = Assert.IsAssignableFrom<UserControl>(window.Content);
                    var body = Assert.IsType<StackPanel>(view.Content);
                    var message = Assert.Single(body.Children.OfType<ScrollViewer>());
                    Assert.Equal("Enter a name.", Assert.IsType<TextBlock>(message.Content).Text);
                    var input = Assert.Single(body.Children.OfType<TextBox>());
                    Assert.Equal(withInput, input.Visibility == Visibility.Visible);
                    if (withInput)
                    {
                        Assert.Equal("Original", input.Text);
                        Assert.Equal("Original", input.SelectedText);
                        input.SetCurrentValue(TextBox.TextProperty, finalText);
                    }

                    var actions = Assert.Single(body.Children.OfType<WrapPanel>());
                    var buttons = actions.Children.OfType<Button>()
                        .Where(button => button.Visibility == Visibility.Visible).ToArray();
                    Assert.Equal(withInput ? 3 : 1, buttons.Length);
                    if (choice == DialogChoice.Dismissed)
                    {
                        window.Close();
                        return;
                    }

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
                catch
                {
                    window.Close();
                    throw;
                }
            }, DispatcherPriority.ApplicationIdle);

            Assert.Equal(new DialogResult(choice, finalText), await result.WaitAsync(Timeout));
        });
    }

    [Theory]
    [InlineData(true, null, true)]
    [InlineData(false, null, true)]
    [InlineData(true, false, false)]
    [InlineData(false, false, false)]
    public Task ShowDialogAsync_CompletedFromView_ClosesWindowAndReturnsResult(
        bool confirm, bool? modal, bool expectedModal)
    {
        return RunDialogTestAsync((_, viewModel) =>
        {
            Assert.Equal(expectedModal, ComponentDispatcher.IsThreadModal);
            viewModel.RequestClose(confirm);
            viewModel.RequestClose(!confirm);
        }, confirm ? DialogChoice.Positive : DialogChoice.Negative, modal: modal);
    }

    [Fact]
    public Task ShowDialogAsync_WindowClosed_ReturnsDismissed()
    {
        return RunDialogTestAsync((window, _) => window.Close(), expectedResult: DialogChoice.Dismissed);
    }

    [Fact]
    public async Task ShowDialogAsync_InvalidViewType_RejectsViewWithoutSubscribing()
    {
        IDialogService service = new DialogService(Dispatcher.CurrentDispatcher);
        var viewModel = new TestViewModel();
        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ShowDialogAsync("Dialog", dialog => dialog.View<TestViewModel, object>(viewModel)));
        Assert.Equal("configure", error.ParamName);
        Assert.False(viewModel.HasCloseSubscribers);
    }

    [Fact]
    public Task ShowDialogAsync_PositiveActionAwaitsValidation_LeavesOpenOnRejection()
    {
        return RunOnDispatcherAsync(async dispatcher =>
        {
            IDialogService service = new DialogService(dispatcher);
            var viewModel = new ValidatingViewModel();
            var result = service.ShowDialogAsync("Dialog",
                dialog => dialog.View<ValidatingViewModel, TestView>(viewModel), modal: false);
            var window = await viewModel.Loaded.Task.WaitAsync(Timeout);
            try
            {
                var shell = Assert.IsAssignableFrom<UserControl>(window.Content);
                var content = Assert.IsType<StackPanel>(shell.Content);
                var footer = Assert.Single(content.Children.OfType<WrapPanel>());
                var ok = Assert.Single(footer.Children.OfType<Button>(), button => button.IsVisible);
                Assert.True(ok.IsDefault);

                ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(1, viewModel.Attempts);
                Assert.False(result.IsCompleted);

                viewModel.FirstAttempt.SetResult(false);
                await dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
                Assert.True(window.IsVisible);
                Assert.False(result.IsCompleted);

                ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(DialogChoice.Positive, (await result.WaitAsync(Timeout)).Choice);
                Assert.Equal(2, viewModel.Attempts);
            }
            finally
            {
                if (window.IsVisible)
                    window.Close();
            }
        });
    }

    [Fact]
    public Task ShowFullScreenDialogAsync_OnWpf_RejectsFullScreen()
    {
        IDialogService service = new DialogService(Dispatcher.CurrentDispatcher);
        return Assert.ThrowsAsync<NotSupportedException>(() =>
            service.ShowFullScreenDialogAsync<TestViewModel, TestView>(new TestViewModel()));
    }

    private static Task RunDialogTestAsync(
        Action<Window, TestViewModel> dismiss, DialogChoice expectedResult, bool? modal = null)
    {
        return RunOnDispatcherAsync(dispatcher => CheckDialogAsync(dispatcher, dismiss, expectedResult, modal));
    }

    private static async Task RunOnDispatcherAsync(Func<Dispatcher, Task> check)
    {
        var dispatcherReady = new TaskCompletionSource<Dispatcher>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            dispatcherReady.SetResult(Dispatcher.CurrentDispatcher);
            Dispatcher.Run();
        })
        {
            IsBackground = true
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        var dispatcher = await dispatcherReady.Task.WaitAsync(Timeout);
        try
        {
            var test = dispatcher.InvokeAsync(() => check(dispatcher));
            await test.Task.Unwrap().WaitAsync(Timeout + Timeout);
        }
        finally
        {
            dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
        }
    }

    private static async Task CheckDialogAsync(
        Dispatcher dispatcher, Action<Window, TestViewModel> dismiss, DialogChoice expectedResult, bool? modal)
    {
        var model = new TestViewModel();
        IDialogService service = new DialogService(dispatcher);
        var result = service.ShowDialogAsync("Dialog", dialog => dialog.View<TestViewModel, TestView>(model), modal: modal ?? true);
        var first = await Task.WhenAny(model.Loaded.Task, result).WaitAsync(Timeout);
        if (first == result)
        {
            await result;
            Assert.Fail("The dialog completed before its view loaded.");
        }

        var window = await model.Loaded.Task;
        try
        {
            Assert.True(window.IsVisible);
            Assert.False(result.IsCompleted);
            var closed = false;
            window.Closed += (_, _) => closed = true;

            dismiss(window, model);

            Assert.Equal(expectedResult, (await result.WaitAsync(Timeout)).Choice);
            Assert.True(closed);
            Assert.False(model.HasCloseSubscribers);
        }
        finally
        {
            if (window.IsVisible)
            {
                window.Close();
            }
        }
    }

    private class TestViewModel : IDialogViewModel
    {
        public event EventHandler<DialogResultEventArgs>? CloseRequested;

        public TaskCompletionSource<Window> Loaded { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool HasCloseSubscribers => CloseRequested is not null;

        public void RequestClose(bool result) => CloseRequested?.Invoke(this, new DialogResultEventArgs(result));
    }

    private sealed class ValidatingViewModel : TestViewModel, IValidatingDialogViewModel
    {
        public TaskCompletionSource<bool> FirstAttempt { get; } = new();
        public int Attempts { get; private set; }

        public Task<bool> TryAcceptAsync() =>
            ++Attempts == 1 ? FirstAttempt.Task : Task.FromResult(true);
    }

    private sealed class TestView : UserControl
    {
        public TestView()
        {
            Loaded += (_, _) =>
            {
                if (DataContext is TestViewModel model && Window.GetWindow(this) is { } window)
                {
                    model.Loaded.TrySetResult(window);
                }
            };
        }
    }
}
