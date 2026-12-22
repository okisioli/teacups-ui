using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Okisioli.Teacups.UI.Behaviors.Avalonia;
using Xunit;

namespace Okisioli.Teacups.UI.Core.Avalonia.Tests;

[Collection(nameof(AvaloniaUiTests))]
public sealed class BehaviorEventTests(AvaloniaUiThread uiThread)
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
        return uiThread.RunAsync(() =>
        {
            var payload = new object();
            var item = new ListBoxItem { DataContext = payload };
            var list = new ListBox();
            list.Items.Add(item);
            var window = new Window { Content = list };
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
                window.Show();
                window.UpdateLayout();
                Assert.False(RaiseDoubleClick(list, list));
                Assert.Empty(calls);

                var succeeds = hasCommand ? canExecute : hasSubscriber;
                Assert.Equal(succeeds, RaiseDoubleClick(list, item));
                Assert.Equal(ExpectedCalls(hasCommand, hasSubscriber, canExecute), calls);
            }
            finally
            {
                behavior.Detach();
                window.Close();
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
        return uiThread.RunAsync(() =>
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
        return uiThread.RunAsync(async () =>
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task Escape_WithText_RaisesEventsAfterSelectingOrClearing(bool selectAllFirst)
    {
        return uiThread.RunAsync(() =>
        {
            const string text = " previous text ";
            var editor = new TextBox { Text = text };
            var behavior = new ClearTextOnEscapeBehavior { SelectAllFirst = selectAllFirst };
            var calls = new List<string>();
            behavior.AllTextSelected += (sender, _) =>
            {
                Assert.Same(behavior, sender);
                Assert.Equal(text, editor.SelectedText);
                calls.Add("selected");
            };
            behavior.TextCleared += (sender, args) =>
            {
                Assert.Same(behavior, sender);
                Assert.Equal(text, args.Item);
                Assert.Equal(string.Empty, editor.Text);
                calls.Add("cleared");
            };

            bool PressEscape()
            {
                var args = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape };
                editor.RaiseEvent(args);
                return args.Handled;
            }

            behavior.Attach(editor);
            try
            {
                Assert.True(PressEscape());
                if (selectAllFirst)
                {
                    Assert.Equal(["selected"], calls);
                    Assert.True(PressEscape());
                }

                Assert.False(PressEscape());
                string[] expected = selectAllFirst ? ["selected", "cleared"] : ["cleared"];
                Assert.Equal(expected, calls);
            }
            finally
            {
                behavior.Detach();
            }
            return Task.CompletedTask;
        });
    }

    private static bool RaiseDoubleClick(ListBox list, Control source)
    {
        var pointer = new Pointer(1, PointerType.Mouse, true);
        var properties = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        var press = new PointerPressedEventArgs(source, pointer, list, default, 0, properties, KeyModifiers.None);
        var args = new TappedEventArgs(InputElement.DoubleTappedEvent, press);
        source.RaiseEvent(args);
        return args.Handled;
    }

    private static void Press(Control control)
    {
        var pointer = new Pointer(1, PointerType.Mouse, true);
        var properties = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        control.RaiseEvent(new PointerPressedEventArgs(control, pointer, control, default, 0, properties, KeyModifiers.None));
    }

    private static bool Release(Control control)
    {
        var pointer = new Pointer(1, PointerType.Mouse, true);
        var properties = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
        var args = new PointerReleasedEventArgs(control, pointer, control, default, 1, properties, KeyModifiers.None, MouseButton.Left);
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
