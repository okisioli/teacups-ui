using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Xunit;

namespace Okisioli.Teacups.UI.Core.Avalonia.Tests;

[Collection(nameof(AvaloniaUiTests))]
public sealed class DialogActionLayoutTests(AvaloniaUiThread uiThread)
{
    [Theory]
    [InlineData(true, true, true, false, 360)]
    [InlineData(true, false, true, false, 360)]
    [InlineData(false, true, true, false, 360)]
    [InlineData(true, true, false, false, 360)]
    [InlineData(true, false, false, false, 360)]
    [InlineData(false, false, false, false, 360)]
    [InlineData(true, true, true, true, 240)]
    public Task ShowDialogAsync_MobileActions_UseAvailableWidth(
        bool neutral, bool negative, bool positive, bool longLabels, double width)
    {
        return uiThread.RunAsync(async () =>
        {
            var root = new RootView { MainContent = new UserControl() };
            root.DialogSheet.CloseTransition = null;
            var window = new Window { Content = root, ShowInTaskbar = false };
            try
            {
                window.Show();
                var service = new DialogService(root.DialogNavigationPage, root.DialogSheet,
                    confirmOnBackNavigation: false);
                var suffix = longLabels ? string.Concat(Enumerable.Repeat(" with the current settings", 4)) : "";
                var result = service.ShowDialogAsync("Settings", dialog =>
                {
                    if (neutral)
                        dialog.Neutral("Back" + suffix);
                    if (negative)
                        dialog.Negative("Discard" + suffix);
                    if (positive)
                        dialog.Positive("Apply" + suffix);
                });

                window.UpdateLayout();
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                var view = Assert.IsType<BuiltInDialogView>(root.DialogSheet.SheetContent);
                var actions = view.FindControl<DialogActionPanel>("Actions")!;
                Assert.Equal(HorizontalAlignment.Right, actions.HorizontalAlignment);
                actions.UseSplitLayout = true;
                actions.HorizontalAlignment = HorizontalAlignment.Stretch;
                actions.InvalidateMeasure();
                actions.Measure(new Size(width, double.PositiveInfinity));
                Assert.Equal(width, actions.DesiredSize.Width);
                actions.Arrange(new Rect(0, 0, width, actions.DesiredSize.Height));

                var buttons = actions.Children.OfType<Button>().Where(button => button.IsVisible).ToArray();
                var expected = new List<DialogChoice>();
                if (neutral)
                    expected.Add(DialogChoice.Neutral);
                if (negative)
                    expected.Add(DialogChoice.Negative);
                if (positive || (!neutral && !negative))
                    expected.Add(DialogChoice.Positive);
                Assert.Equal(expected, buttons.Select(button => Assert.IsType<DialogChoice>(button.Tag)));

                foreach (var button in buttons)
                {
                    Assert.True(button.Bounds.Width > 0 && button.Bounds.Height > 0, $"Expected laid out {button.Tag}; button {button.Bounds}, panel {actions.Bounds}.");
                    Assert.InRange(button.Bounds.Left, 0, width);
                    Assert.InRange(button.Bounds.Right, 0, width);
                    Assert.InRange(button.Bounds.Bottom, 0, actions.Bounds.Height);
                }

                if (neutral)
                    Assert.Equal(buttons[0].Margin.Left, buttons[0].Bounds.Left);
                if (expected[^1] != DialogChoice.Neutral)
                    Assert.Equal(width - buttons[^1].Margin.Right, buttons[^1].Bounds.Right);

                for (var index = 1; index < buttons.Length; index++)
                {
                    var previous = buttons[index - 1].Bounds;
                    var current = buttons[index].Bounds;
                    if (longLabels)
                        Assert.True(previous.Bottom <= current.Top);
                    else
                    {
                        Assert.Equal(previous.Top, current.Top);
                        Assert.True(previous.Right <= current.Left);
                    }
                }

                buttons[^1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Equal(expected[^1], (await result.WaitAsync(AvaloniaUiThread.Timeout)).Choice);
            }
            finally
            {
                window.Close();
            }
        });
    }
}
