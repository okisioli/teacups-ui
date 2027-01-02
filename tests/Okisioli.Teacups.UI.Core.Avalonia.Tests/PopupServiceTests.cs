using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Xunit;

namespace Okisioli.Teacups.UI.Core.Avalonia.Tests;

[Collection(nameof(AvaloniaUiTests))]
public sealed class PopupServiceTests(AvaloniaUiThread uiThread)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ShowToast_FluentTheme_ShowsOpaqueBackground(bool darkMode)
    {
        return uiThread.RunAsync(() =>
        {
            var root = new RootView();
            var window = new Window
            {
                Content = root,
                RequestedThemeVariant = darkMode ? ThemeVariant.Dark : ThemeVariant.Light,
                ShowInTaskbar = false
            };
            try
            {
                window.Show();
                new PopupService(root).ShowToast("Settings saved.");
                window.UpdateLayout();

                var toast = Assert.IsAssignableFrom<Control>(root.ToastContent);
                var surface = Assert.Single(toast.GetVisualDescendants().OfType<Border>(), border => border.Name == "Surface");
                var background = Assert.IsAssignableFrom<ISolidColorBrush>(surface.Background);
                Assert.Equal(byte.MaxValue, background.Color.A);
                Assert.Equal(1d, background.Opacity);
            }
            finally
            {
                window.Close();
            }

            return Task.CompletedTask;
        });
    }

    [Fact]
    public Task ShowToast_AlreadyShowing_DisplaysNextToastAfterFirstCloses()
    {
        return uiThread.RunAsync(async () =>
        {
            var root = new RootView();
            var window = new Window { Content = root, ShowInTaskbar = false };
            try
            {
                window.Show();
                var service = new PopupService(root);
                service.ShowToast("First");
                var first = Assert.IsAssignableFrom<Control>(root.ToastContent);
                service.ShowToast("Second", ToastDuration.Long);

                Assert.Same(first, root.ToastContent);
                Assert.Null(root.SnackbarContent);
                await WaitUntilAsync(() => root.ToastContent is not null && root.ToastContent != first);

                window.UpdateLayout();
                Assert.Contains(root.ToastContent!.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Second");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public Task ShowSnackbar_ReplacedAndActionSelected_InvokesOnlyLatestActionOnce()
    {
        return uiThread.RunAsync(async () =>
        {
            var root = new RootView();
            var window = new Window { Content = root, ShowInTaskbar = false };
            try
            {
                window.Show();
                var service = new PopupService(root);
                var replacedCount = 0;
                var actionCount = 0;
                service.ShowSnackbar("First", "Undo", () => replacedCount++);
                var first = Assert.IsAssignableFrom<Control>(root.SnackbarContent);
                var previousButton = Assert.Single(first.GetVisualDescendants().OfType<Button>());

                service.ShowSnackbar("Second", "Retry", () => actionCount++);
                previousButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert.Same(first, root.SnackbarContent);
                await WaitUntilAsync(() => root.SnackbarContent is not null && root.SnackbarContent != first);

                var actionButton = Assert.Single(root.SnackbarContent!.GetVisualDescendants().OfType<Button>());
                Assert.Equal("RETRY", actionButton.Content);
                actionButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                actionButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                await WaitUntilAsync(() => root.SnackbarContent is null);

                Assert.Equal(0, replacedCount);
                Assert.Equal(1, actionCount);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public Task ShowSnackbar_ShortDuration_TimesOutWithoutInvokingAction()
    {
        return uiThread.RunAsync(async () =>
        {
            var root = new RootView();
            var window = new Window { Content = root, ShowInTaskbar = false };
            try
            {
                window.Show();
                var service = new PopupService(root);
                var actionCount = 0;
                service.ShowSnackbar("Timed message", "Retry", () => actionCount++, SnackbarDuration.Short);
                Assert.NotNull(root.SnackbarContent);

                await WaitUntilAsync(() => root.SnackbarContent is null).WaitAsync(TimeSpan.FromSeconds(5));

                Assert.Equal(0, actionCount);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(AvaloniaUiThread.Timeout);
        while (!condition())
        {
            await Task.Delay(20, timeout.Token);
        }
    }
}
