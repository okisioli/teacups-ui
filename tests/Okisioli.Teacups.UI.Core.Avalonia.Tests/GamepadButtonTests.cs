using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Xunit;

namespace Okisioli.Teacups.UI.Core.Avalonia.Tests;

[Collection(nameof(AvaloniaUiTests))]
public sealed class GamepadButtonTests(AvaloniaUiThread uiThread)
{
    [Theory]
    [InlineData(0, 0, 0, false, GamepadButtonSelection.Center)]
    [InlineData(-60, 0, 0, false, GamepadButtonSelection.Left)]
    [InlineData(60, 0, 0, false, GamepadButtonSelection.Right)]
    [InlineData(0, 0, 0, true, GamepadButtonSelection.Center)]
    [InlineData(-60, 0, 0, true, GamepadButtonSelection.Left)]
    [InlineData(60, 0, 0, true, GamepadButtonSelection.Right)]
    [InlineData(0, -72, 0, true, null)]
    [InlineData(0, 72, 0, true, null)]
    [InlineData(60, -80, 0, true, null)]
    [InlineData(60, 80, 0, true, null)]
    [InlineData(60, -71, 0, true, GamepadButtonSelection.Right)]
    [InlineData(60, 71, 0, true, GamepadButtonSelection.Right)]
    [InlineData(60, 0, -80, true, GamepadButtonSelection.Right)]
    [InlineData(60, 0, 80, true, GamepadButtonSelection.Right)]
    [InlineData(-36, 0, 0, true, GamepadButtonSelection.Left, GamepadButtonSelectionMode.TwoChoice)]
    [InlineData(36, 0, 0, true, GamepadButtonSelection.Right, GamepadButtonSelectionMode.TwoChoice)]
    [InlineData(0, 0, 0, false, null, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Center, 20)]
    [InlineData(36, 40, 0, true, null, GamepadButtonSelectionMode.TwoChoice)]
    [InlineData(80, 0, 0, true, null, GamepadButtonSelectionMode.TwoChoice)]
    [InlineData(72, 0, 0, true, GamepadButtonSelection.Left, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Left)]
    [InlineData(144, 0, 0, true, GamepadButtonSelection.Right, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Left)]
    [InlineData(-144, 0, 0, true, GamepadButtonSelection.Left, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Right)]
    [InlineData(-72, 0, 0, true, GamepadButtonSelection.Right, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Right)]
    [InlineData(0, 0, 0, false, GamepadButtonSelection.Center, GamepadButtonSelectionMode.FreeChoice, HorizontalAlignment.Left)]
    [InlineData(144, 0, 0, true, GamepadButtonSelection.Right, GamepadButtonSelectionMode.FreeChoice, HorizontalAlignment.Left)]
    [InlineData(-144, 0, 0, true, GamepadButtonSelection.Left, GamepadButtonSelectionMode.FreeChoice, HorizontalAlignment.Right)]
    public Task PointerRelease_AtGestureDestination_ReportsOneOutcome(
        double x, double y, double verticalDetour, bool hold, GamepadButtonSelection? expected,
        GamepadButtonSelectionMode mode = GamepadButtonSelectionMode.FreeChoice,
        HorizontalAlignment alignment = HorizontalAlignment.Center, double pressOffset = 0) => uiThread.RunAsync(async () =>
    {
        var gamepad = new GamepadButton { SelectionMode = mode, HorizontalContentAlignment = alignment };
        var thumb = gamepad.FindControl<Button>("ThumbButton")!;
        var pickerChoices = gamepad.FindControl<Grid>("PickerChoices")!;
        var thumbLayer = Assert.IsType<Grid>(thumb.Parent);
        bool pickerFaded = false;
        bool thumbLayerDimmed = false;
        var window = new Window { Content = gamepad, Width = 300, Height = 260, ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
        var outcome = new TaskCompletionSource<GamepadButtonSelection?>(TaskCreationOptions.RunContinuationsAsynchronously);
        int reports = 0;
        gamepad.Confirmed += (_, e) =>
        {
            reports++;
            outcome.TrySetResult(e.Selection);
        };
        gamepad.Cancelled += (_, _) =>
        {
            reports++;
            outcome.TrySetResult(null);
        };

        try
        {
            window.Show();
            window.UpdateLayout();
            var pointer = new Pointer(1, PointerType.Mouse, true);
            Point launcher = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, gamepad)!.Value;
            Assert.Equal(300, gamepad.Bounds.Width);
            Assert.Equal(alignment switch
            {
                HorizontalAlignment.Left => thumb.Width / 2,
                HorizontalAlignment.Right => gamepad.Bounds.Width - thumb.Width / 2,
                _ => gamepad.Bounds.Width / 2
            }, launcher.X, 1);
            Point idleCenter = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value;
            Point start = idleCenter + new Vector(pressOffset, 0);
            var press = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            thumb.RaiseEvent(new PointerPressedEventArgs(thumb, pointer, window, start, 0, press, KeyModifiers.None));
            Assert.True(gamepad.IsGestureActive);
            Assert.Same(gamepad, pointer.Captured);

            var destination = start + new Vector(x, y);
            var move = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
            if (hold)
            {
                // Exercise collapse after the picker is visible.
                await Task.Delay(TimeSpan.FromMilliseconds(250));
                Assert.True(pickerChoices.Opacity > 0);
                if (mode == GamepadButtonSelectionMode.TwoChoice)
                {
                    Assert.True(thumbLayer.Opacity < 1);
                    Assert.True(Assert.IsType<ScaleTransform>(thumbLayer.RenderTransform).ScaleX < 1);
                }
            }
            if (verticalDetour != 0)
            {
                gamepad.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, gamepad, pointer,
                    window, start + new Vector(0, verticalDetour), 1, move, KeyModifiers.None));
                Assert.Equal(start.Y, thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value.Y);
            }
            gamepad.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, gamepad, pointer,
                window, destination, 2, move, KeyModifiers.None));
            Assert.Equal(start.Y, thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value.Y);
            pickerChoices.PropertyChanged += (_, e) =>
            {
                if (e.Property == Visual.OpacityProperty && pickerChoices.Opacity < 1)
                {
                    pickerFaded = true;
                }
            };
            thumbLayer.PropertyChanged += (_, e) =>
            {
                if (e.Property == Visual.OpacityProperty && thumbLayer.Opacity < 1)
                {
                    thumbLayerDimmed = true;
                }
            };
            var release = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
            gamepad.RaiseEvent(new PointerReleasedEventArgs(gamepad, pointer, window, destination, 3, release,
                KeyModifiers.None, MouseButton.Left));

            Assert.Equal(expected, await outcome.Task.WaitAsync(AvaloniaUiThread.Timeout));
            Assert.False(gamepad.IsGestureActive);
            Assert.Null(pointer.Captured);
            Assert.Equal(1, reports);
            Assert.True(!hold || pickerFaded);
            if (mode == GamepadButtonSelectionMode.FreeChoice)
            {
                Assert.False(thumbLayerDimmed);
            }
            Assert.Equal(1, thumb.Opacity);
            Assert.Equal(idleCenter, thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task ThumbClick_WithCustomBrushes_ConfirmsCenter() => uiThread.RunAsync(() =>
    {
        var gamepad = new GamepadButton();
        var thumb = gamepad.FindControl<Button>("ThumbButton")!;
        var leftChoice = gamepad.FindControl<Button>("LeftChoice")!;
        var rightChoice = gamepad.FindControl<Button>("RightChoice")!;
        Assert.Equal(Color.Parse("#00FA9A"), Assert.IsAssignableFrom<ISolidColorBrush>(gamepad.CenterBrush).Color);
        Assert.Equal(Color.Parse("#F44336"), Assert.IsAssignableFrom<ISolidColorBrush>(gamepad.LeftBrush).Color);
        Assert.Equal(Color.Parse("#0088CC"), Assert.IsAssignableFrom<ISolidColorBrush>(gamepad.RightBrush).Color);

        gamepad.CenterBrush = Brushes.Orange;
        gamepad.LeftBrush = new LinearGradientBrush();
        gamepad.RightBrush = Brushes.Purple;
        AutomationProperties.SetName(gamepad, "Add task");
        Assert.Same(gamepad.CenterBrush, thumb.Background);
        Assert.Same(gamepad.LeftBrush, leftChoice.Background);
        Assert.Same(gamepad.RightBrush, rightChoice.Background);
        Assert.Equal("Add task", AutomationProperties.GetName(thumb));

        var choices = new List<GamepadButtonSelection>();
        gamepad.Confirmed += (_, e) => choices.Add(e.Selection);
        thumb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(GamepadButtonSelection.Center, Assert.Single(choices));
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(Key.Left, GamepadButtonSelection.Left)]
    [InlineData(Key.Right, GamepadButtonSelection.Right)]
    [InlineData(Key.Escape, null)]
    public Task KeyboardActivation_InTwoChoiceMode_OpensPickerForExplicitSelection(Key key, GamepadButtonSelection? expected)
        => uiThread.RunAsync(async () =>
    {
        var gamepad = new GamepadButton { SelectionMode = GamepadButtonSelectionMode.TwoChoice };
        var thumb = gamepad.FindControl<Button>("ThumbButton")!;
        var leftChoice = gamepad.FindControl<Button>("LeftChoice")!;
        var rightChoice = gamepad.FindControl<Button>("RightChoice")!;
        var window = new Window { Content = gamepad, Width = 300, Height = 260, ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
        var outcome = new TaskCompletionSource<GamepadButtonSelection?>(TaskCreationOptions.RunContinuationsAsynchronously);
        gamepad.Confirmed += (_, e) => outcome.TrySetResult(e.Selection);
        gamepad.Cancelled += (_, _) => outcome.TrySetResult(null);

        try
        {
            window.Show();
            window.UpdateLayout();
            thumb.Focus();
            thumb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.True(gamepad.IsGestureActive);
            Assert.False(outcome.Task.IsCompleted);
            Assert.True(leftChoice.IsFocused);
            Assert.True(rightChoice.Focusable);
            Assert.Equal("Left choice", AutomationProperties.GetName(leftChoice));
            Assert.Equal("Right choice", AutomationProperties.GetName(rightChoice));

            leftChoice.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key });
            if (expected is not null)
            {
                var target = expected == GamepadButtonSelection.Left ? leftChoice : rightChoice;
                Assert.True(target.IsFocused);
                target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            Assert.Equal(expected, await outcome.Task.WaitAsync(AvaloniaUiThread.Timeout));
            Assert.False(gamepad.IsGestureActive);
            Assert.True(thumb.IsFocused);
            Assert.False(leftChoice.IsVisible);
            Assert.False(rightChoice.IsVisible);
        }
        finally
        {
            window.Close();
        }
    });
}
