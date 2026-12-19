using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Xunit;

namespace Okisioli.Teacups.UI.Core.WPF.Tests;

public sealed class DialogServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    [Theory]
    [InlineData(DialogChoice.Confirm, false, null)]
    [InlineData(DialogChoice.Confirm, true, "")]
    [InlineData(DialogChoice.Cancel, true, "Edited")]
    [InlineData(DialogChoice.Alternative, true, "Edited")]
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
                    dialog.WithInput("Original").Confirm("Rename").Cancel("Cancel").Alternative("Skip");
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
                    var message = Assert.Single(FindDescendants<ScrollViewer>(view));
                    Assert.Equal("Enter a name.", Assert.IsType<TextBlock>(message.Content).Text);
                    var input = Assert.Single(FindDescendants<TextBox>(view));
                    Assert.Equal(withInput, input.Visibility == Visibility.Visible);
                    if (withInput)
                    {
                        Assert.Equal("Original", input.Text);
                        Assert.Equal("Original", input.SelectedText);
                        input.SetCurrentValue(TextBox.TextProperty, finalText);
                    }

                    var buttons = FindDescendants<Button>(view)
                        .Where(button => button.Visibility == Visibility.Visible).ToArray();
                    Assert.Equal(withInput ? 3 : 1, buttons.Length);
                    if (withInput)
                    {
                        var inputRight = input.TranslatePoint(new Point(input.ActualWidth, 0), view).X;
                        var buttonRight = buttons.Max(button =>
                            button.TranslatePoint(new Point(button.ActualWidth, 0), view).X);
                        Assert.Equal(inputRight, buttonRight, precision: 3);
                    }
                    if (choice == DialogChoice.Dismissed)
                    {
                        window.Close();
                        return;
                    }

                    if (choice == DialogChoice.Confirm && withInput)
                    {
                        var cancel = Assert.Single(buttons, button => Equals(button.Tag, DialogChoice.Cancel));
                        var enter = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Enter)
                        {
                            RoutedEvent = Keyboard.PreviewKeyDownEvent
                        };
                        cancel.RaiseEvent(enter);
                        Assert.True(enter.Handled);
                        return;
                    }

                    var label = choice switch
                    {
                        DialogChoice.Cancel => "Cancel",
                        DialogChoice.Alternative => "Skip",
                        _ => withInput ? "Rename" : "OK"
                    };
                    var button = Assert.Single(buttons, button => Equals(button.Content, label));
                    Assert.Equal(choice == DialogChoice.Confirm, button.IsDefault);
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
        }, confirm ? DialogChoice.Confirm : DialogChoice.Cancel, modal: modal);
    }

    [Fact]
    public Task ShowDialogAsync_WindowClosed_ReturnsDismissed()
    {
        return RunDialogTestAsync((window, _) => window.Close(), expectedResult: DialogChoice.Dismissed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task ShowDialogAsync_Escape_OnlyDismissesModelessWindow(bool modal)
    {
        return RunDialogTestAsync((window, model) =>
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Escape)
            {
                RoutedEvent = Keyboard.KeyDownEvent
            };
            window.RaiseEvent(args);
            Assert.True(args.Handled);
            Assert.Equal(modal, window.IsVisible);
            if (modal)
                model.RequestClose(true);
        }, modal ? DialogChoice.Confirm : DialogChoice.Dismissed, modal);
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
    public Task ShowFullScreenDialogAsync_OnWpf_RejectsFullScreen()
    {
        IDialogService service = new DialogService(Dispatcher.CurrentDispatcher);
        return Assert.ThrowsAsync<NotSupportedException>(() =>
            service.ShowFullScreenDialogAsync<TestViewModel, TestView>(new TestViewModel()));
    }

    private static IEnumerable<T> FindDescendants<T>(DependencyObject parent) where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (child is T match)
                yield return match;

            foreach (var descendant in FindDescendants<T>(child))
                yield return descendant;
        }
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
