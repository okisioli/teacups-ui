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
        }, confirm, modal: modal);
    }

    [Fact]
    public Task ShowDialogAsync_WindowClosed_ReturnsFalse()
    {
        return RunDialogTestAsync((window, _) => window.Close(), expectedResult: false);
    }

    [Fact]
    public async Task ShowDialogAsync_InvalidViewType_RejectsViewWithoutSubscribing()
    {
        IDialogService service = new DialogService(Dispatcher.CurrentDispatcher);
        var viewModel = new TestViewModel();
        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            service.ShowDialogAsync<TestViewModel, object>(viewModel));
        Assert.Equal("TView", error.ParamName);
        Assert.False(viewModel.HasCloseSubscribers);
    }

    [Theory]
    [InlineData(false, WindowState.Normal)]
    [InlineData(true, WindowState.Maximized)]
    public Task ShowDialogAsync_FullScreenOption_UsesExpectedWindowState(bool fullScreen, WindowState expected)
    {
        return RunDialogTestAsync((window, _) =>
        {
            Assert.Equal(expected, window.WindowState);
            window.Close();
        }, expectedResult: false, fullScreen: fullScreen);
    }

    private static async Task RunDialogTestAsync(
        Action<Window, TestViewModel> dismiss, bool expectedResult, bool fullScreen = false, bool? modal = null)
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
            var test = dispatcher.InvokeAsync(() => CheckDialogAsync(dispatcher, dismiss, expectedResult, fullScreen, modal));
            await test.Task.Unwrap().WaitAsync(Timeout + Timeout);
        }
        finally
        {
            dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);
        }
    }

    private static async Task CheckDialogAsync(
        Dispatcher dispatcher, Action<Window, TestViewModel> dismiss, bool expectedResult, bool fullScreen, bool? modal)
    {
        var model = new TestViewModel();
        IDialogService service = new DialogService(dispatcher);
        var result = service.ShowDialogAsync<TestViewModel, TestView>(model, fullScreen: fullScreen, modal: modal);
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

            Assert.Equal(expectedResult, await result.WaitAsync(Timeout));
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

    private sealed class TestViewModel : IDialogViewModel
    {
        public event EventHandler<DialogResultEventArgs>? CloseRequested;

        public TaskCompletionSource<Window> Loaded { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool HasCloseSubscribers => CloseRequested is not null;

        public void RequestClose(bool result) => CloseRequested?.Invoke(this, new DialogResultEventArgs(result));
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
