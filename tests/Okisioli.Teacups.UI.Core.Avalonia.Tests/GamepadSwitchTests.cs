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
    [InlineData(true, 0, 0, false)]
    [InlineData(false, 70, 70, true)]
    [InlineData(true, -70, -70, false)]
    [InlineData(false, 70, 0, false)]
    [InlineData(false, 70, 70, false, 72)]
    public Task PointerRelease_WithTapOrDrag_CommitsOnlyTheReleaseTarget(
        bool initialValue, double moveX, double releaseX, bool expected, double releaseY = 0) => uiThread.RunAsync(() =>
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
            window.Show();
            window.UpdateLayout();
            var pointer = new Pointer(1, PointerType.Mouse, true);
            Point start = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value;
            var press = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            thumb.RaiseEvent(new PointerPressedEventArgs(thumb, pointer, window, start, 0, press, KeyModifiers.None));
            Assert.Same(track, pointer.Captured);

            var move = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
            track.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, track, pointer,
                window, start + new Vector(moveX, 0), 1, move, KeyModifiers.None));
            Assert.Equal(initialValue, source.IsChecked);
            Assert.Same(initialValue ^ (moveX != 0) ? gamepad.RightIconGeometry : gamepad.LeftIconGeometry, icon.Data);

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

        return Task.CompletedTask;
    });

    [Fact]
    public Task PointerPress_WhenSwipedAway_FadesBothSurfacesBackWithoutFlipping() => uiThread.RunAsync(async () =>
    {
        var gamepad = new GamepadSwitch();
        var track = gamepad.FindControl<Grid>("SwitchTrack")!;
        var fill = gamepad.FindControl<Border>("TrackFill")!;
        var thumb = gamepad.FindControl<ToggleButton>("ThumbButton")!;
        var window = CreateWindow(gamepad);

        try
        {
            window.Show();
            window.UpdateLayout();
            var pointer = new Pointer(1, PointerType.Mouse, true);
            Point start = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value;
            var press = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            thumb.RaiseEvent(new PointerPressedEventArgs(thumb, pointer, window, start, 0, press, KeyModifiers.None));

            await Task.Delay(TimeSpan.FromMilliseconds(350));

            Color left = Assert.IsAssignableFrom<ISolidColorBrush>(gamepad.LeftBrush).Color;
            Color right = Assert.IsAssignableFrom<ISolidColorBrush>(gamepad.RightBrush).Color;
            Color thumbPreview = Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color;
            Color trackPreview = Assert.IsAssignableFrom<ISolidColorBrush>(fill.Background).Color;
            Assert.NotEqual(left, thumbPreview);
            Assert.NotEqual(right, thumbPreview);
            Assert.NotEqual(left, trackPreview);
            Assert.NotEqual(right, trackPreview);
            Assert.False(gamepad.IsChecked);
            Assert.Equal(start, thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value);

            Point destination = start + new Vector(0, -80);
            var move = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
            track.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, track, pointer,
                window, destination, 1, move, KeyModifiers.None));
            Assert.NotEqual(left, Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color);
            Assert.NotEqual(left, Assert.IsAssignableFrom<ISolidColorBrush>(fill.Background).Color);

            await Task.Delay(TimeSpan.FromMilliseconds(400));

            Assert.Equal(left, Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color);
            Assert.Equal(left, Assert.IsAssignableFrom<ISolidColorBrush>(fill.Background).Color);
            var release = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
            track.RaiseEvent(new PointerReleasedEventArgs(track, pointer, window, destination, 2, release,
                KeyModifiers.None, MouseButton.Left));
            Assert.False(gamepad.IsChecked);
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
}
