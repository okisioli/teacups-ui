using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Xunit;
using AvaloniaPath = Avalonia.Controls.Shapes.Path;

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
    [InlineData(-200, 0, 0, true, GamepadButtonSelection.Left)]
    [InlineData(200, 0, 0, true, GamepadButtonSelection.Right)]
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
    [InlineData(-200, 0, 0, true, GamepadButtonSelection.Left, GamepadButtonSelectionMode.TwoChoice)]
    [InlineData(200, 0, 0, true, GamepadButtonSelection.Right, GamepadButtonSelectionMode.TwoChoice)]
    [InlineData(200, 40, 0, true, null, GamepadButtonSelectionMode.TwoChoice)]
    [InlineData(0, 0, 0, false, GamepadButtonSelection.Left, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Left, 20)]
    [InlineData(80, 0, 0, true, GamepadButtonSelection.Right, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Left)]
    [InlineData(-80, 0, 0, true, GamepadButtonSelection.Left, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Right)]
    [InlineData(320, 0, 0, true, GamepadButtonSelection.Right, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Left)]
    [InlineData(-320, 0, 0, true, GamepadButtonSelection.Left, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Right)]
    [InlineData(0, 0, 0, false, GamepadButtonSelection.Right, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Right, -20)]
    [InlineData(40, 0, 0, true, null, GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Left)]
    [InlineData(0, 0, 0, false, GamepadButtonSelection.Center, GamepadButtonSelectionMode.ThreeChoice, HorizontalAlignment.Left)]
    [InlineData(80, 0, 0, true, GamepadButtonSelection.Left, GamepadButtonSelectionMode.ThreeChoice, HorizontalAlignment.Left)]
    [InlineData(160, 0, 0, true, GamepadButtonSelection.Right, GamepadButtonSelectionMode.ThreeChoice, HorizontalAlignment.Left)]
    [InlineData(-80, 0, 0, true, GamepadButtonSelection.Right, GamepadButtonSelectionMode.ThreeChoice, HorizontalAlignment.Right)]
    [InlineData(-160, 0, 0, true, GamepadButtonSelection.Left, GamepadButtonSelectionMode.ThreeChoice, HorizontalAlignment.Right)]
    [InlineData(320, 0, 0, true, GamepadButtonSelection.Right, GamepadButtonSelectionMode.ThreeChoice, HorizontalAlignment.Left)]
    [InlineData(-320, 0, 0, true, GamepadButtonSelection.Left, GamepadButtonSelectionMode.ThreeChoice, HorizontalAlignment.Right)]
    public Task PointerRelease_AtGestureDestination_ReportsOneOutcome(
        double x, double y, double verticalDetour, bool hold, GamepadButtonSelection? expected,
        GamepadButtonSelectionMode mode = GamepadButtonSelectionMode.ThreeChoice,
        HorizontalAlignment alignment = HorizontalAlignment.Center, double pressOffset = 0) => uiThread.RunAsync(async () =>
    {
        var gamepad = new GamepadButton { SelectionMode = mode, HorizontalContentAlignment = alignment };
        var thumb = gamepad.FindControl<Button>("ThumbButton")!;
        var left = gamepad.FindControl<Button>("LeftChoice")!;
        var right = gamepad.FindControl<Button>("RightChoice")!;
        var track = gamepad.FindControl<Grid>("Track")!;
        var pickerChoices = gamepad.FindControl<Grid>("PickerChoices")!;
        var thumbLayer = Assert.IsType<Grid>(thumb.Parent);
        bool centeredPair = mode == GamepadButtonSelectionMode.TwoChoice && alignment == HorizontalAlignment.Center;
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
            double launcherInset = track.Height / 2;
            Assert.InRange(launcher.X - (alignment switch
            {
                HorizontalAlignment.Left => launcherInset,
                HorizontalAlignment.Right => gamepad.Bounds.Width - launcherInset,
                _ => gamepad.Bounds.Width / 2
            }), -0.5, 0.5);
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
                if (centeredPair)
                {
                    Assert.True(thumbLayer.Opacity < 1);
                    Assert.True(Assert.IsType<ScaleTransform>(thumbLayer.RenderTransform).ScaleX < 1);
                }
                else
                {
                    Assert.Equal(1, thumbLayer.Opacity);
                }

                if (alignment != HorizontalAlignment.Center)
                {
                    Control[] choices = mode == GamepadButtonSelectionMode.TwoChoice
                        ? [left, right]
                        : [gamepad.FindControl<Border>("CenterChoiceBackdrop")!, left, right];
                    Assert.All(choices, choice => Assert.True(choice.IsVisible));
                    var positions = choices.Select(choice => choice.TranslatePoint(default, window)!.Value.X)
                        .OrderBy(x => x)
                        .ToArray();
                    Assert.Equal(mode == GamepadButtonSelectionMode.TwoChoice ? 2 : 3, positions.Length);
                    double trackStart = track.TranslatePoint(default, window)!.Value.X;
                    double padding = launcherInset - thumb.Width / 2;
                    Assert.InRange(positions[0] - trackStart, padding - 1, padding + 1);
                    Assert.InRange(trackStart + track.Bounds.Width - (positions[^1] + thumb.Bounds.Width),
                        padding - 1, padding + 1);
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
            if (!centeredPair)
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

    [Theory]
    [InlineData(GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Center, 36, 0, GamepadButtonSelection.Right)]
    [InlineData(GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Center, -36, 0, GamepadButtonSelection.Left, true)]
    [InlineData(GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Left, 80, 40, GamepadButtonSelection.Right)]
    [InlineData(GamepadButtonSelectionMode.TwoChoice, HorizontalAlignment.Right, -80, -40, GamepadButtonSelection.Left)]
    [InlineData(GamepadButtonSelectionMode.ThreeChoice, HorizontalAlignment.Center, -80, 0, GamepadButtonSelection.Left)]
    [InlineData(GamepadButtonSelectionMode.ThreeChoice, HorizontalAlignment.Left, 160, 120, GamepadButtonSelection.Right)]
    [InlineData(GamepadButtonSelectionMode.ThreeChoice, HorizontalAlignment.Right, -80, -120, GamepadButtonSelection.Right)]
    public Task PointerMove_AcrossChoices_AnimatesTheOutlineAndThumb(
        GamepadButtonSelectionMode mode, HorizontalAlignment alignment, double choiceOffset, double gapOffset,
        GamepadButtonSelection expected, bool darkTheme = false)
        => uiThread.RunAsync(async () =>
    {
        var gamepad = new GamepadButton
        {
            SelectionMode = mode,
            HorizontalContentAlignment = alignment,
            CenterBrush = Brushes.Yellow,
            LeftBrush = Brushes.Red,
            RightBrush = Brushes.Blue
        };
        var thumb = gamepad.FindControl<Button>("ThumbButton")!;
        var thumbLayer = Assert.IsType<Grid>(thumb.Parent);
        var thumbMotion = Assert.IsType<TranslateTransform>(thumb.RenderTransform);
        var thumbIcon = gamepad.FindControl<AvaloniaPath>("ThumbIcon")!;
        var thumbRotation = Assert.IsType<RotateTransform>(thumbIcon.RenderTransform);
        var trackOutline = gamepad.FindControl<Border>("TrackOutline")!;
        var window = new Window
        {
            Content = gamepad, Width = 300, Height = 260, ShowInTaskbar = false, ShowActivated = false, Opacity = 0,
            RequestedThemeVariant = darkTheme ? ThemeVariant.Dark : ThemeVariant.Light
        };
        var pointer = new Pointer(1, PointerType.Mouse, true);
        var samples = new List<Color>();
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        gamepad.Cancelled += (_, _) => cancelled.TrySetResult();

        Color OutlineColor() => Assert.IsAssignableFrom<ISolidColorBrush>(trackOutline.BorderBrush).Color;

        try
        {
            window.Show();
            window.UpdateLayout();
            Point start = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value;
            var press = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            var move = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
            void MoveTo(double offset) => gamepad.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent,
                gamepad, pointer, window, start + new Vector(offset, 0), 1, move, KeyModifiers.None));

            Color restingColor = Assert.IsAssignableFrom<ISolidColorBrush>(thumb.Background).Color;
            thumb.RaiseEvent(new PointerPressedEventArgs(thumb, pointer, window, start, 0, press, KeyModifiers.None));
            if (mode == GamepadButtonSelectionMode.TwoChoice && alignment == HorizontalAlignment.Center)
            {
                Assert.Equal(restingColor, OutlineColor());
                Assert.False(thumbIcon.IsVisible);
            }

            await Task.Delay(TimeSpan.FromMilliseconds(300));
            Color initial = OutlineColor();
            var choiceBrush = expected == GamepadButtonSelection.Left ? gamepad.LeftBrush : gamepad.RightBrush;
            Color target = Assert.IsAssignableFrom<ISolidColorBrush>(choiceBrush).Color;
            var leftIcon = gamepad.FindControl<AvaloniaPath>("LeftChoiceIcon")!;
            var rightIcon = gamepad.FindControl<AvaloniaPath>("RightChoiceIcon")!;
            Assert.False(leftIcon.IsVisible);
            Assert.False(rightIcon.IsVisible);
            trackOutline.PropertyChanged += (_, e) =>
            {
                if (e.Property == Border.BorderBrushProperty)
                {
                    samples.Add(OutlineColor());
                }
            };

            MoveTo(choiceOffset);
            await Task.Delay(TimeSpan.FromMilliseconds(320));
            Assert.Equal(target, OutlineColor());
            Assert.Same(expected == GamepadButtonSelection.Left ? gamepad.LeftIconBrush : gamepad.RightIconBrush, thumbIcon.Fill);
            Assert.Contains(samples, color => color != initial && color != target);
            Assert.Equal(choiceOffset, thumbMotion.X, 1);
            Assert.Equal(Math.Sign(choiceOffset), Math.Sign(thumbRotation.Angle));
            Assert.Equal(1, thumbLayer.Opacity);
            Assert.True(thumbIcon.IsVisible);
            Assert.False(leftIcon.IsVisible);
            Assert.False(rightIcon.IsVisible);

            samples.Clear();
            MoveTo(gapOffset);
            await Task.Delay(TimeSpan.FromMilliseconds(300));
            if (mode == GamepadButtonSelectionMode.TwoChoice)
            {
                Assert.True(thumbIcon.IsVisible);
                Assert.Equal(choiceOffset, thumbMotion.X, 1);
                Assert.Equal(target, OutlineColor());
                Assert.Empty(samples);

                double oppositeOffset = alignment == HorizontalAlignment.Center ? -choiceOffset : 0;
                Color opposite = expected == GamepadButtonSelection.Left ? Colors.Blue : Colors.Red;
                MoveTo(oppositeOffset);
                await Task.Delay(TimeSpan.FromMilliseconds(650));
                Assert.Equal(opposite, OutlineColor());
                Assert.Equal(oppositeOffset, thumbMotion.X, 1);
                Assert.Equal(90 * Math.Sign(oppositeOffset), thumbRotation.Angle, 1);
                Assert.Same(expected == GamepadButtonSelection.Left ? gamepad.RightIconBrush : gamepad.LeftIconBrush,
                    thumbIcon.Fill);
                Assert.Contains(samples, color => color != target && color != opposite);
                Assert.All(samples, color => Assert.Equal(0, color.G));

                MoveTo(gapOffset);
                var release = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
                gamepad.RaiseEvent(new PointerReleasedEventArgs(gamepad, pointer, window, start + new Vector(gapOffset, 0),
                    2, release, KeyModifiers.None, MouseButton.Left));
                await cancelled.Task.WaitAsync(AvaloniaUiThread.Timeout);
            }
            else if (alignment == HorizontalAlignment.Center)
            {
                Color neutral = Assert.IsAssignableFrom<ISolidColorBrush>(gamepad.CenterBrush).Color;
                Assert.Equal(neutral, OutlineColor());
                Assert.Contains(samples, color => color != target && color != neutral);
            }
            else
            {
                Assert.Equal(target, OutlineColor());
                Assert.Empty(samples);
                Color left = Assert.IsAssignableFrom<ISolidColorBrush>(gamepad.LeftBrush).Color;
                var angles = new List<double>();
                thumbRotation.PropertyChanged += (_, e) =>
                {
                    if (e.Property == RotateTransform.AngleProperty)
                    {
                        angles.Add(thumbRotation.Angle);
                    }
                };
                double firstAngle = alignment == HorizontalAlignment.Left ? 180 : -90;
                double nextAngle = alignment == HorizontalAlignment.Left ? 90 : -180;
                Assert.Equal(firstAngle, thumbRotation.Angle, 1);

                async Task AssertRotationAsync(double offset, double from, double to)
                {
                    angles.Clear();
                    MoveTo(offset);
                    await Task.Delay(TimeSpan.FromMilliseconds(650));
                    Assert.Equal(to, thumbRotation.Angle, 1);
                    Assert.Contains(angles, angle => angle > Math.Min(from, to) && angle < Math.Max(from, to));
                }

                await AssertRotationAsync(alignment == HorizontalAlignment.Left ? 80 : -160, firstAngle, nextAngle);
                Assert.Equal(left, OutlineColor());
                Assert.Contains(samples, color => color != target && color != left);
                await AssertRotationAsync(choiceOffset, nextAngle, firstAngle);
            }
        }
        finally
        {
            window.Close();
        }
    });

    [Theory]
    [InlineData(GamepadButtonSelectionMode.ThreeChoice, true, -80)]
    [InlineData(GamepadButtonSelectionMode.ThreeChoice, false, 80)]
    [InlineData(GamepadButtonSelectionMode.TwoChoice, false, -36)]
    public Task PointerSelection_WithCustomGeometry_UpdatesIconAndRestoresSharedGeometry(
        GamepadButtonSelectionMode mode, bool rotate, double offset) => uiThread.RunAsync(async () =>
    {
        var shared = Geometry.Parse("M0 10 L5 0 L10 10 Z");
        var center = Geometry.Parse("M0 0 H10 V10 H0 Z");
        var left = Geometry.Parse("M0 5 L5 0 L10 5 L5 10 Z");
        var gamepad = new GamepadButton
        {
            SelectionMode = mode,
            Rotate = rotate,
            ShowAllChoiceIcons = true,
            IconGeometry = shared,
            CenterIconGeometry = center,
            LeftIconGeometry = left,
            RightIconGeometry = Geometry.Parse(string.Empty)
        };
        var thumb = gamepad.FindControl<Button>("ThumbButton")!;
        var thumbIcon = gamepad.FindControl<AvaloniaPath>("ThumbIcon")!;
        var rotation = Assert.IsType<RotateTransform>(thumbIcon.RenderTransform);
        var leftIcon = gamepad.FindControl<AvaloniaPath>("LeftChoiceIcon")!;
        var rightIcon = gamepad.FindControl<AvaloniaPath>("RightChoiceIcon")!;
        var window = new Window { Content = gamepad, Width = 300, Height = 260, ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
        var opacitySamples = new List<double>();
        thumbIcon.PropertyChanged += (_, e) =>
        {
            if (e.Property == Visual.OpacityProperty)
            {
                opacitySamples.Add(thumbIcon.Opacity);
            }
        };

        try
        {
            window.Show();
            window.UpdateLayout();
            Assert.Same(shared, thumbIcon.Data);
            Assert.Same(left, leftIcon.Data);
            Assert.Same(shared, rightIcon.Data);
            var centerBackdrop = gamepad.FindControl<Border>("CenterChoiceBackdrop")!;
            var centerIcon = gamepad.FindControl<AvaloniaPath>("CenterChoiceIcon")!;
            Assert.False(centerBackdrop.IsVisible);
            Assert.Same(mode == GamepadButtonSelectionMode.ThreeChoice ? center : shared, centerIcon.Data);

            var pointer = new Pointer(1, PointerType.Mouse, true);
            Point start = thumb.TranslatePoint(new Rect(thumb.Bounds.Size).Center, window)!.Value;
            var press = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
            var move = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
            thumb.RaiseEvent(new PointerPressedEventArgs(thumb, pointer, window, start, 0, press, KeyModifiers.None));
            Assert.Same(mode == GamepadButtonSelectionMode.ThreeChoice ? center : shared, thumbIcon.Data);
            Assert.True(leftIcon.IsVisible);
            Assert.True(rightIcon.IsVisible);
            Assert.Equal(mode == GamepadButtonSelectionMode.ThreeChoice, centerBackdrop.IsVisible);

            gamepad.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, gamepad, pointer, window,
                start + new Vector(offset, 0), 1, move, KeyModifiers.None));
            await Task.Delay(TimeSpan.FromMilliseconds(350));
            Assert.Same(offset < 0 ? left : shared, thumbIcon.Data);
            Assert.Same(offset < 0 ? gamepad.LeftIconBrush : gamepad.RightIconBrush, thumbIcon.Fill);
            Assert.Equal(1, thumbIcon.Opacity);
            if (rotate)
            {
                Assert.Empty(opacitySamples);
            }
            else
            {
                Assert.Equal(0, rotation.Angle);
                Assert.Contains(opacitySamples, opacity => opacity == 0);
            }

            // Start a second snap, then cancel before its icon fade can finish.
            gamepad.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, gamepad, pointer, window,
                start + new Vector(-offset, 0), 1, move, KeyModifiers.None));
            thumb.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
            await Task.Delay(TimeSpan.FromMilliseconds(250));
            Assert.False(gamepad.IsGestureActive);
            Assert.Same(shared, thumbIcon.Data);
            Assert.Same(gamepad.CenterIconBrush, thumbIcon.Fill);
            Assert.Equal(1, thumbIcon.Opacity);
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
        var thumbIcon = gamepad.FindControl<AvaloniaPath>("ThumbIcon")!;
        var leftIcon = gamepad.FindControl<AvaloniaPath>("LeftChoiceIcon")!;
        var rightIcon = gamepad.FindControl<AvaloniaPath>("RightChoiceIcon")!;
        Assert.Equal(Colors.Black, Assert.IsAssignableFrom<ISolidColorBrush>(thumbIcon.Fill).Color);
        Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(leftIcon.Fill).Color);
        Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(rightIcon.Fill).Color);

        gamepad.CenterIconBrush = Brushes.Navy;
        gamepad.LeftIconBrush = new LinearGradientBrush();
        gamepad.RightIconBrush = Brushes.Gold;
        gamepad.CenterBrush = Brushes.Orange;
        gamepad.LeftBrush = new LinearGradientBrush();
        gamepad.RightBrush = Brushes.Purple;
        AutomationProperties.SetName(gamepad, "Add task");
        Assert.Same(gamepad.CenterBrush, thumb.Background);
        Assert.Same(gamepad.LeftBrush, leftChoice.Background);
        Assert.Same(gamepad.RightBrush, rightChoice.Background);
        Assert.Same(gamepad.CenterIconBrush, thumbIcon.Fill);
        Assert.Same(gamepad.LeftIconBrush, leftIcon.Fill);
        Assert.Same(gamepad.RightIconBrush, rightIcon.Fill);
        Assert.Equal("Add task", AutomationProperties.GetName(thumb));

        var choices = new List<GamepadButtonSelection>();
        gamepad.Confirmed += (_, e) => choices.Add(e.Selection);
        thumb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(GamepadButtonSelection.Center, Assert.Single(choices));
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(Key.Left, GamepadButtonSelection.Left, HorizontalAlignment.Center)]
    [InlineData(Key.Right, GamepadButtonSelection.Right, HorizontalAlignment.Center)]
    [InlineData(Key.Escape, null, HorizontalAlignment.Center)]
    [InlineData(Key.Left, GamepadButtonSelection.Left, HorizontalAlignment.Left)]
    [InlineData(Key.Right, GamepadButtonSelection.Right, HorizontalAlignment.Right)]
    public Task KeyboardActivation_InTwoChoiceMode_OpensPickerForExplicitSelection(
        Key key, GamepadButtonSelection? expected, HorizontalAlignment alignment)
        => uiThread.RunAsync(async () =>
    {
        var gamepad = new GamepadButton { SelectionMode = GamepadButtonSelectionMode.TwoChoice, HorizontalContentAlignment = alignment };
        var thumb = gamepad.FindControl<Button>("ThumbButton")!;
        var leftChoice = gamepad.FindControl<Button>("LeftChoice")!;
        var rightChoice = gamepad.FindControl<Button>("RightChoice")!;
        var leftIcon = gamepad.FindControl<AvaloniaPath>("LeftChoiceIcon")!;
        var rightIcon = gamepad.FindControl<AvaloniaPath>("RightChoiceIcon")!;
        var thumbIcon = gamepad.FindControl<AvaloniaPath>("ThumbIcon")!;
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
            Assert.True(leftIcon.IsVisible);
            Assert.False(rightIcon.IsVisible);
            Assert.False(thumbIcon.IsVisible);
            Assert.True(rightChoice.Focusable);
            Assert.Equal("Left choice", AutomationProperties.GetName(leftChoice));
            Assert.Equal("Right choice", AutomationProperties.GetName(rightChoice));

            leftChoice.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key });
            if (expected is not null)
            {
                var target = expected == GamepadButtonSelection.Left ? leftChoice : rightChoice;
                Assert.True(target.IsFocused);
                Assert.Equal(target == leftChoice, leftIcon.IsVisible);
                Assert.Equal(target == rightChoice, rightIcon.IsVisible);
                target.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            Assert.Equal(expected, await outcome.Task.WaitAsync(AvaloniaUiThread.Timeout));
            Assert.False(gamepad.IsGestureActive);
            Assert.True(thumb.IsFocused);
            Assert.True(thumbIcon.IsVisible);
            Assert.False(leftChoice.IsVisible);
            Assert.False(rightChoice.IsVisible);
        }
        finally
        {
            window.Close();
        }
    });
}
