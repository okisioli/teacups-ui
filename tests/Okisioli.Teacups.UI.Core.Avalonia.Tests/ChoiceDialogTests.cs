using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Xunit;

namespace Okisioli.Teacups.UI.Core.Avalonia.Tests;

[Collection(nameof(AvaloniaUiTests))]
public sealed class ChoiceDialogTests(AvaloniaUiThread uiThread)
{
    [Theory]
    [InlineData(DialogChoice.Positive, false)]
    [InlineData(DialogChoice.Positive, true)]
    [InlineData(DialogChoice.Negative, true)]
    [InlineData(DialogChoice.Neutral, true)]
    [InlineData(DialogChoice.Dismissed, true)]
    public Task ShowChoiceDialogAsync_SelectionAndActions_ReturnsExpectedOutcome(DialogChoice choice, bool withButtons)
    {
        return uiThread.RunAsync(async () =>
        {
            var root = new RootView { MainContent = new UserControl() };
            root.DialogSheet.OpenTransition = null;
            root.DialogSheet.CloseTransition = null;
            var window = new Window { Width = 400, Height = 500, Content = root, ShowInTaskbar = false };
            try
            {
                window.Show();
                var service = new DialogService(root.DialogNavigationPage, root.DialogSheet, confirmOnBackNavigation: false);
                var options = Enumerable.Range(1, 50).ToArray();
                var modal = choice != DialogChoice.Dismissed;
                var result = withButtons
                    ? service.ShowChoiceDialogAsync("Choose a number", options,
                        dialog => dialog.Positive("Select").Negative("Cancel").Neutral("Skip"), modal)
                    : service.ShowChoiceDialogAsync("Choose a number", options);

                window.UpdateLayout();
                Assert.Equal(modal, root.DialogSheet.IsModal);
                var surface = root.DialogSheet.FindControl<ContentPresenter>("SheetContentPresenter")!;
                Assert.Equal(new Thickness(16), surface.Margin);
                Assert.Equal(root.DialogSheet.Bounds.Size.Deflate(surface.Margin), surface.Bounds.Size);

                var view = Assert.IsAssignableFrom<UserControl>(root.DialogSheet.SheetContent);
                var layout = Assert.IsType<Grid>(view.Content);
                var scroll = Assert.Single(layout.Children.OfType<ScrollViewer>());
                var items = Assert.IsType<ItemsControl>(scroll.Content);
                var radios = items.GetVisualDescendants().OfType<RadioButton>().ToArray();
                Assert.Equal(options.Length, radios.Length);
                Assert.True(scroll.Viewport.Height > 0);
                Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
                var actions = Assert.Single(layout.Children.OfType<WrapPanel>());
                var buttons = actions.Children.OfType<Button>().Where(button => button.IsVisible).ToArray();
                Assert.Equal(withButtons ? 3 : 0, buttons.Length);
                var positive = Assert.Single(actions.Children.OfType<Button>(), button => button.IsDefault);
                Assert.False(positive.IsEnabled);

                window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                if (modal)
                {
                    Assert.True(root.DialogSheet.IsExpanded);
                    scroll.Offset = new Vector(0, scroll.Extent.Height - scroll.Viewport.Height);
                    var last = radios[^1];
                    Assert.Equal("50", Assert.IsType<TextBlock>(last.Content).Text);
                    if (withButtons)
                    {
                        radios[0].SetCurrentValue(RadioButton.IsCheckedProperty, true);
                        Assert.True(positive.IsEnabled);
                    }

                    last.SetCurrentValue(RadioButton.IsCheckedProperty, true);
                    if (withButtons)
                    {
                        Assert.False(radios[0].IsChecked);
                        Assert.False(result.IsCompleted);
                        Assert.Single(buttons, button => Equals(button.Tag, choice))
                            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                }

                var expected = modal
                    ? new ChoiceDialogResult<int>(choice, options.Length - 1, options[^1])
                    : new ChoiceDialogResult<int>(DialogChoice.Dismissed, null, default);
                Assert.Equal(expected, await result.WaitAsync(AvaloniaUiThread.Timeout));
                Assert.Null(root.DialogSheet.SheetContent);
                Assert.Equal(new Thickness(0), surface.Margin);
            }
            finally
            {
                window.Close();
            }
        });
    }
}
