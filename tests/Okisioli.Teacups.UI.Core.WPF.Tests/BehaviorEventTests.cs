using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Okisioli.Teacups.UI.Behaviors.WPF;
using Xunit;

namespace Okisioli.Teacups.UI.Core.WPF.Tests;

public sealed class BehaviorEventTests
{
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    public Task ItemDoubleClicked_ValidItem_DispatchesToConfiguredConsumers(
        bool hasCommand, bool hasSubscriber, bool canExecute)
    {
        return WpfUiThread.RunAsync(_ =>
        {
            var payload = new object();
            var item = new ListBoxItem { DataContext = payload };
            var list = new ListBox();
            var calls = new List<string>();
            var behavior = new ListBoxDoubleClickBehavior();
            if (hasCommand)
                behavior.Command = new RecordingCommand(payload, calls, canExecute, () => item.DataContext = new object());
            if (hasSubscriber)
            {
                behavior.ItemDoubleClicked += (sender, args) =>
                {
                    Assert.Same(behavior, sender);
                    Assert.Same(payload, args.Item);
                    calls.Add("event");
                };
            }

            behavior.Attach(list);
            try
            {
                Assert.False(RaiseDoubleClick(list, list));
                Assert.Empty(calls);

                var succeeds = hasCommand ? canExecute : hasSubscriber;
                Assert.Equal(succeeds, RaiseDoubleClick(list, item));
                Assert.Equal(ExpectedCalls(hasCommand, hasSubscriber, canExecute), calls);
            }
            finally
            {
                behavior.Detach();
            }
            return Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    public Task LongPressed_HoldElapsed_DispatchesBeforeRelease(
        bool hasCommand, bool hasSubscriber, bool canExecute)
    {
        return WpfUiThread.RunAsync(_ =>
        {
            var payload = new object();
            var control = new Border { DataContext = payload };
            var calls = new List<string>();
            var behavior = new LongPressBehavior { Duration = TimeSpan.Zero };
            if (hasCommand)
                behavior.Command = new RecordingCommand(payload, calls, canExecute, () => control.DataContext = new object());
            if (hasSubscriber)
            {
                behavior.LongPressed += (sender, args) =>
                {
                    Assert.Same(behavior, sender);
                    Assert.Same(payload, args.Item);
                    calls.Add("event");
                };
            }

            behavior.Attach(control);
            try
            {
                Press(control);
                Assert.Equal(ExpectedCalls(hasCommand, hasSubscriber, canExecute), calls);
                Assert.Equal(hasCommand ? canExecute : hasSubscriber, Release(control));
                Assert.Equal(ExpectedCalls(hasCommand, hasSubscriber, canExecute), calls);
            }
            finally
            {
                behavior.Detach();
            }
            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task LongPressed_EarlyRelease_DoesNotRaiseEvent()
    {
        return WpfUiThread.RunAsync(async _ =>
        {
            var control = new Border();
            var behavior = new LongPressBehavior { Duration = TimeSpan.FromMilliseconds(50) };
            var count = 0;
            behavior.LongPressed += (_, _) => count++;
            behavior.Attach(control);
            try
            {
                Press(control);
                Assert.False(Release(control));
                await Task.Delay(TimeSpan.FromMilliseconds(100));
                Assert.Equal(0, count);
            }
            finally
            {
                behavior.Detach();
            }
        });
    }

    private static bool RaiseDoubleClick(ListBox list, DependencyObject source)
    {
        var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
        {
            RoutedEvent = Control.MouseDoubleClickEvent,
            Source = source
        };
        list.RaiseEvent(args);
        return args.Handled;
    }

    private static void Press(UIElement control)
    {
        control.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
        {
            RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent
        });
    }

    private static bool Release(UIElement control)
    {
        var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, 1, MouseButton.Left)
        {
            RoutedEvent = UIElement.PreviewMouseLeftButtonUpEvent
        };
        control.RaiseEvent(args);
        return args.Handled;
    }

    private static string[] ExpectedCalls(bool hasCommand, bool hasSubscriber, bool canExecute)
    {
        if (!hasCommand)
            return hasSubscriber ? ["event"] : [];
        if (!canExecute)
            return ["canExecute"];

        return hasSubscriber ? ["canExecute", "execute", "event"] : ["canExecute", "execute"];
    }

    private sealed class RecordingCommand(object expected, List<string> calls, bool canExecute, Action executed) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter)
        {
            Assert.Same(expected, parameter);
            calls.Add("canExecute");
            return canExecute;
        }

        public void Execute(object? parameter)
        {
            Assert.Same(expected, parameter);
            calls.Add("execute");
            executed();
        }
    }
}
