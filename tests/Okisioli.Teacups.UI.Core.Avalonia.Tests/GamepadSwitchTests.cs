using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Xunit;
using AvaloniaPath = Avalonia.Controls.Shapes.Path;

namespace Okisioli.Teacups.UI.Core.Avalonia.Tests;

[Collection(nameof(AvaloniaUiTests))]
public sealed class GamepadSwitchTests(AvaloniaUiThread uiThread)
{
    [Theory]
    [InlineData(false, 0, 0, true)]
    [InlineData(false, 0, 0, true, 25)]
    [InlineData(true, 0, 0, false)]
    [InlineData(false, 70, 70, true)]
    [InlineData(true, -70, -70, false)]
    [InlineData(false, 200, 200, true)]
    [InlineData(true, -200, -200, false)]
    [InlineData(false, -200, -200, false)]
    [InlineData(true, 200, 200, true)]
    [InlineData(false, 0, 200, true)]
    [InlineData(false, 70, 0, false)]
    [InlineData(false, 70, 70, false, 72)]
    [InlineData(false, 200, 200, false, 72)]
    public Task PointerRelease_WithTapOrDrag_CommitsOnlyTheReleaseTarget(
        bool initialValue, double moveX, double releaseX, bool expected, double releaseY = 0) => uiThread.RunAsync(async () =>
    {
        var source = new GamepadSwitch { IsChecked = initialValue };
        var gamepad = new GamepadSwitch
        {
            LeftIconGeometry = Geometry.Parse("M0,0 L20,20"),
            RightIconGeometry = Geometry.Parse("M0,20 L20,0")
        };
        using var binding = gamepad.Bind(GamepadSwitch.IsCheckedProperty,
            new Binding(nameof(GamepadSwitch.IsChecked)) { Source = source });
        var track = gamepad.FindControl<Grid>("SwitchTrack")!;
        var thumb = gamepad.FindControl<ToggleButton>("ThumbButton")!;
        var icon = gamepad.FindControl<AvaloniaPath>("ThumbIcon")!;
        var window = CreateWindow(gamepad);

        try
        {
            await ShowAtRestAsync(window, initialValue);
            var pointer = new Pointer(1, PointerType.Mouse, true);
            Point start = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value;
            var press = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            thumb.RaiseEvent(new PointerPressedEventArgs(thumb, pointer, window, start, 0, press, KeyModifiers.None));
            Assert.Same(track, pointer.Captured);

            var move = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
            track.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, track, pointer,
                window, start + new Vector(moveX, 0), 1, move, KeyModifiers.None));
            Assert.Equal(initialValue, source.IsChecked);
            bool previewRight = moveX == 0 ? initialValue : moveX > 0;
            Assert.Same(previewRight ? gamepad.RightIconGeometry : gamepad.LeftIconGeometry, icon.Data);

            var release = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
            track.RaiseEvent(new PointerReleasedEventArgs(track, pointer, window, start + new Vector(releaseX, releaseY),
                2, release, KeyModifiers.None, MouseButton.Left));
            Assert.Null(pointer.Captured);
            Assert.Equal(expected, source.IsChecked);
            Assert.Equal(expected, gamepad.IsChecked);
            Assert.Equal((bool?)expected, thumb.IsChecked);
            Assert.Same(expected ? gamepad.RightIconGeometry : gamepad.LeftIconGeometry, icon.Data);
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(false, 350, 0.5, "#3A7EA0")]
    [InlineData(true, 650, 0.25, "#1D83B6")]
    public Task PointerPress_WhenMovedHorizontallyThenVertically_KeepsPreviewUntilVerticalExit(
        bool initialValue, int durationMs, double tint, string expectedTint) => uiThread.RunAsync(async () =>
    {
        var gamepad = new GamepadSwitch { IsChecked = initialValue };
        Assert.Equal(TimeSpan.FromMilliseconds(350), gamepad.PressAnimationDuration);
        Assert.Equal(0.5, gamepad.PressPreviewTint);
        gamepad.PressAnimationDuration = TimeSpan.FromMilliseconds(durationMs);
        gamepad.PressPreviewTint = tint;
        var track = gamepad.FindControl<Grid>("SwitchTrack")!;
        var fill = gamepad.FindControl<Border>("TrackFill")!;
        var thumb = gamepad.FindControl<ToggleButton>("ThumbButton")!;
        var window = CreateWindow(gamepad);

        try
        {
            await ShowAtRestAsync(window, initialValue);
            var pointer = new Pointer(1, PointerType.Mouse, true);
            Point start = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value;
            var press = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            thumb.RaiseEvent(new PointerPressedEventArgs(thumb, pointer, window, start, 0, press, KeyModifiers.None));

            var move = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
            track.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, track, pointer,
                window, start + new Vector(0, -25), 1, move, KeyModifiers.None));
            await Task.Delay(gamepad.PressAnimationDuration / 2);

            Color original = Assert.IsAssignableFrom<ISolidColorBrush>(initialValue ? gamepad.RightBrush : gamepad.LeftBrush).Color;
            Color alternate = Assert.IsAssignableFrom<ISolidColorBrush>(initialValue ? gamepad.LeftBrush : gamepad.RightBrush).Color;
            Color thumbPreview = Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color;
            Color trackPreview = Assert.IsAssignableFrom<ISolidColorBrush>(fill.Background).Color;
            Assert.NotEqual(original, thumbPreview);
            Assert.NotEqual(alternate, thumbPreview);
            Assert.NotEqual(original, trackPreview);
            Assert.NotEqual(alternate, trackPreview);
            Assert.Equal(initialValue, gamepad.IsChecked);
            double nudge = (track.Width - track.Height) * 0.30 * (initialValue ? -1 : 1);
            double progress = (thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value.X - start.X) / nudge;
            Assert.InRange(progress, 0.01, 0.99);

            await Task.Delay(gamepad.PressAnimationDuration / 2 + TimeSpan.FromMilliseconds(100));

            Assert.Equal(Color.Parse(expectedTint), Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color);
            Assert.Equal(Color.Parse(expectedTint), Assert.IsAssignableFrom<ISolidColorBrush>(fill.Background).Color);
            double previewX = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value.X;
            Assert.InRange(previewX, start.X + nudge - 0.5, start.X + nudge + 0.5);

            Point beyondSide = start + new Vector(initialValue ? -200 : 200, 0);
            track.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, track, pointer,
                window, beyondSide, 2, move, KeyModifiers.None));
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            Assert.Equal(Color.Parse(expectedTint), Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color);
            Assert.Equal(Color.Parse(expectedTint), Assert.IsAssignableFrom<ISolidColorBrush>(fill.Background).Color);
            Assert.Equal(initialValue, gamepad.IsChecked);

            Point destination = beyondSide + new Vector(0, -80);
            track.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, track, pointer,
                window, destination, 3, move, KeyModifiers.None));
            Assert.NotEqual(original, Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color);
            Assert.NotEqual(original, Assert.IsAssignableFrom<ISolidColorBrush>(fill.Background).Color);

            await Task.Delay(gamepad.PressAnimationDuration + TimeSpan.FromMilliseconds(100));

            Assert.Equal(original, Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color);
            Assert.Equal(original, Assert.IsAssignableFrom<ISolidColorBrush>(fill.Background).Color);
            Assert.Equal(start, thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value);
            var release = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
            track.RaiseEvent(new PointerReleasedEventArgs(track, pointer, window, destination, 4, release,
                KeyModifiers.None, MouseButton.Left));
            Assert.Equal(initialValue, gamepad.IsChecked);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task PointerRelease_WithTintedPreview_FadesToFullTargetColor() => uiThread.RunAsync(async () =>
    {
        var gamepad = new GamepadSwitch
        {
            LeftBrush = Brushes.Black,
            RightBrush = Brushes.White,
            PressAnimationDuration = TimeSpan.FromMilliseconds(100)
        };
        var track = gamepad.FindControl<Grid>("SwitchTrack")!;
        var fill = gamepad.FindControl<Border>("TrackFill")!;
        var thumb = gamepad.FindControl<ToggleButton>("ThumbButton")!;
        var window = CreateWindow(gamepad);

        try
        {
            await ShowAtRestAsync(window, false);
            var pointer = new Pointer(1, PointerType.Mouse, true);
            Point start = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value;
            var press = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            thumb.RaiseEvent(new PointerPressedEventArgs(thumb, pointer, window, start, 0, press, KeyModifiers.None));
            await Task.Delay(TimeSpan.FromMilliseconds(200));
            Assert.False(gamepad.IsChecked);
            Assert.Equal(Color.Parse("#808080"), Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color);
            Assert.Equal(Color.Parse("#808080"), Assert.IsAssignableFrom<ISolidColorBrush>(fill.Background).Color);

            var release = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
            track.RaiseEvent(new PointerReleasedEventArgs(track, pointer, window, start, 1, release,
                KeyModifiers.None, MouseButton.Left));
            Assert.True(gamepad.IsChecked);
            Assert.NotEqual(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color);
            await Task.Delay(TimeSpan.FromMilliseconds(340));
            Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color);
            Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(fill.Background).Color);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task KeyboardActivation_WithBindings_TogglesAndSelectsEitherState() => uiThread.RunAsync(() =>
    {
        var gamepad = new GamepadSwitch();
        var thumb = gamepad.FindControl<ToggleButton>("ThumbButton")!;
        var window = CreateWindow(gamepad);

        try
        {
            window.Show();
            window.UpdateLayout();
            thumb.Focus();
            thumb.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Space });
            thumb.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Space });
            Assert.True(gamepad.IsChecked);

            thumb.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Left });
            Assert.False(gamepad.IsChecked);
            thumb.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Right });
            Assert.True(gamepad.IsChecked);
        }
        finally
        {
            window.Close();
        }

        return Task.CompletedTask;
    });

    private static Window CreateWindow(GamepadSwitch gamepad) => new()
    {
        Content = gamepad,
        Width = 300,
        Height = 200,
        ShowInTaskbar = false,
        ShowActivated = false,
        Opacity = 0
    };

    private static async Task ShowAtRestAsync(Window window, bool initiallyChecked)
    {
        window.Show();
        window.UpdateLayout();
        if (initiallyChecked)
        {
            // Let the initial snap to the bound value finish before pressing the thumb.
            await Task.Delay(TimeSpan.FromMilliseconds(275));
        }
    }
}
