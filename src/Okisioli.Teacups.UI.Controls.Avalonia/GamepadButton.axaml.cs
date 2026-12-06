using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;

namespace Okisioli.Teacups.UI.Controls.Avalonia;

/// <summary>
/// A button that reveals two or three choices for a horizontal drag.
/// </summary>
/// <remarks>
/// Dragging up or down and releasing cancels the gesture. Moving back before releasing resumes selection.
/// Set <see cref="ContentControl.HorizontalContentAlignment"/> to <c>Left</c> or <c>Right</c> to
/// anchor the launcher at that edge and reveal the choices inward. The default is <c>Center</c>.
/// In centered two-choice mode, drag to either choice to confirm it. With left or right alignment,
/// tap to confirm the choice at that edge or drag inward to confirm the other one.
/// In two-choice mode, keyboard activation opens the picker for explicit selection.
/// </remarks>
public partial class GamepadButton : UserControl
{
    // Gesture tuning: distances are device-independent pixels, threshold is a fraction of side travel.
    private const double SideTravel = 80;
    private const double SelectionThreshold = 0.35;
    private const double CenteredPairSpacing = 8;
    private const double ChoiceDragThreshold = 8;
    private const double UnselectedOpacity = 0.65;
    private const double SelectionRotationDegrees = 90;
    // Try 0.5 for half speed, 1.0 / 3 for one-third speed, or 0.25 for quarter speed.
    private const double IconRotationSpeedMultiplier = 1.0 / 3;
    private const double VerticalCancelDistance = 72;
    private const double IdleWashOpacity = 0.08;
    private const double BaseWashOpacity = 0.14;
    private const double ExtraWashOpacity = 0.10;
    // Expansion and closing are tuned independently. Quick taps close in proportion to the visible reveal.
    private static readonly TimeSpan RevealDuration = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan QuickTapThreshold = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan QuickTapMaxClosingDuration = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan RetractionDuration = TimeSpan.FromMilliseconds(160);
    // Shared by the opening choices and the closing picker fade.
    private static readonly TimeSpan PickerFadeDuration = TimeSpan.FromMilliseconds(120);
    // How much of the fade runs before retraction ends; clamped to the shorter duration.
    private static readonly TimeSpan PickerFadeOverlap = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan ChoiceFadeDuration = TimeSpan.FromMilliseconds(80);
    private static readonly TimeSpan SelectionFadeDuration = TimeSpan.FromMilliseconds(150);
    private static readonly TimeSpan TrackColorFadeDuration = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan SelectionSnapDuration = TimeSpan.FromMilliseconds(180);
    private static readonly TimeSpan IconRotationDuration =
        TimeSpan.FromMilliseconds(SelectionSnapDuration.TotalMilliseconds / IconRotationSpeedMultiplier);

    public static readonly StyledProperty<IBrush> CenterBrushProperty =
        AvaloniaProperty.Register<GamepadButton, IBrush>(nameof(CenterBrush), new ImmutableSolidColorBrush(Color.Parse("#00FA9A")));

    public static readonly StyledProperty<IBrush> LeftBrushProperty =
        AvaloniaProperty.Register<GamepadButton, IBrush>(nameof(LeftBrush), new ImmutableSolidColorBrush(Color.Parse("#F44336")));

    public static readonly StyledProperty<IBrush> RightBrushProperty =
        AvaloniaProperty.Register<GamepadButton, IBrush>(nameof(RightBrush), new ImmutableSolidColorBrush(Color.Parse("#0088CC")));

    public static readonly StyledProperty<GamepadButtonSelectionMode> SelectionModeProperty =
        AvaloniaProperty.Register<GamepadButton, GamepadButtonSelectionMode>(nameof(SelectionMode),
            GamepadButtonSelectionMode.ThreeChoice);

    public static readonly DirectProperty<GamepadButton, bool> IsGestureActiveProperty =
        AvaloniaProperty.RegisterDirect<GamepadButton, bool>(nameof(IsGestureActive), control => control.IsGestureActive);

    private readonly TranslateTransform leftOffset;
    private readonly TranslateTransform rightOffset;
    private readonly TranslateTransform thumbOffset;
    private readonly RotateTransform iconRotation;
    private readonly ScaleTransform thumbScale;
    private IPointer? activePointer;
    private Point pressPosition;
    private GamepadButtonSelection? selection;
    private IBrush? trackBrush;
    private double leftTarget;
    private double rightTarget;
    private double selectionProgress;
    private long pressTimestamp;
    private long selectionTimestamp;
    private CancellationTokenSource? revealAnimation;
    private CancellationTokenSource? releaseAnimation;
    private bool isGestureActive;
    private bool keyboardPickerOpen;

    static GamepadButton()
    {
        ForegroundProperty.OverrideDefaultValue<GamepadButton>(new ImmutableSolidColorBrush(Color.Parse("#181B20")));
        HorizontalContentAlignmentProperty.OverrideDefaultValue<GamepadButton>(HorizontalAlignment.Center);
    }

    public GamepadButton()
    {
        InitializeComponent();
        leftOffset = (TranslateTransform)LeftChoice.RenderTransform!;
        rightOffset = (TranslateTransform)RightChoice.RenderTransform!;
        iconRotation = (RotateTransform)ThumbIcon.RenderTransform!;
        thumbOffset = (TranslateTransform)ThumbButton.RenderTransform!;
        thumbScale = (ScaleTransform)ThumbLayer.RenderTransform!;
        TrackFill.Opacity = IdleWashOpacity;
        SetTrackBrush(CenterBrush);
        UpdateDockPadding();
        ThumbButton.Background = CenterBrush;
        ThumbButton.Transitions = [new BrushTransition { Property = Button.BackgroundProperty, Duration = SelectionFadeDuration }];
        ThumbLayer.Transitions = [Transition(OpacityProperty, RevealDuration)];
        thumbScale.Transitions =
        [
            Transition(ScaleTransform.ScaleXProperty, RevealDuration),
            Transition(ScaleTransform.ScaleYProperty, RevealDuration)
        ];
        leftOffset.Transitions = PositionTransitions(RevealDuration);
        rightOffset.Transitions = PositionTransitions(RevealDuration);
        thumbOffset.Transitions = PositionTransitions(SelectionSnapDuration);
        iconRotation.Transitions =
        [
            new DoubleTransition
            {
                Property = RotateTransform.AngleProperty,
                Duration = IconRotationDuration,
                Easing = new SineEaseInOut()
            }
        ];
        Track.Transitions = [Transition(WidthProperty, RevealDuration)];
        TrackFill.Transitions = [Transition(OpacityProperty, RevealDuration), TrackColorTransition(Border.BackgroundProperty)];
        TrackOutline.Transitions = [TrackColorTransition(Border.BorderBrushProperty)];

        // Capture before Button handles the press, so touch and mouse share the same drag flow.
        ThumbButton.AddHandler(PointerPressedEvent, OnPress, RoutingStrategies.Tunnel);
        PointerMoved += OnMove;
        PointerReleased += OnRelease;
        PointerCaptureLost += OnCaptureLost;
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) => CancelGesture();
    }

    /// <summary>Gets or sets the center choice brush. Defaults to <c>#00FA9A</c>.</summary>
    public IBrush CenterBrush
    {
        get => GetValue(CenterBrushProperty);
        set => SetValue(CenterBrushProperty, value);
    }

    /// <summary>Gets or sets the left choice brush. Defaults to <c>#F44336</c>.</summary>
    public IBrush LeftBrush
    {
        get => GetValue(LeftBrushProperty);
        set => SetValue(LeftBrushProperty, value);
    }

    /// <summary>Gets or sets the right choice brush. Defaults to <c>#0088CC</c>.</summary>
    public IBrush RightBrush
    {
        get => GetValue(RightBrushProperty);
        set => SetValue(RightBrushProperty, value);
    }

    /// <summary>Gets or sets the available choices. Defaults to <see cref="GamepadButtonSelectionMode.ThreeChoice"/>.</summary>
    public GamepadButtonSelectionMode SelectionMode
    {
        get => GetValue(SelectionModeProperty);
        set => SetValue(SelectionModeProperty, value);
    }

    /// <summary>Gets whether the picker is open or closing.</summary>
    public bool IsGestureActive
    {
        get => isGestureActive;
        private set => SetAndRaise(IsGestureActiveProperty, ref isGestureActive, value);
    }

    /// <summary>Occurs when an activation or a completed drag confirms a choice.</summary>
    public event EventHandler<GamepadButtonConfirmedEventArgs>? Confirmed;

    /// <summary>Occurs when an open picker closes without confirming a choice.</summary>
    public event EventHandler? Cancelled;

    private bool IsTwoChoice => SelectionMode == GamepadButtonSelectionMode.TwoChoice;

    private bool IsDocked => HorizontalContentAlignment is HorizontalAlignment.Left or HorizontalAlignment.Right;

    private bool UsesCenteredThreeChoice => !IsTwoChoice && !IsDocked;

    private double TrackPadding => (Track.Height - ThumbButton.Width) / 2;

    private GamepadButtonSelection? LauncherChoice => (IsTwoChoice, HorizontalContentAlignment) switch
    {
        (false, _) => GamepadButtonSelection.Center,
        (true, HorizontalAlignment.Left) => GamepadButtonSelection.Left,
        (true, HorizontalAlignment.Right) => GamepadButtonSelection.Right,
        _ => null
    };

    private double LauncherCenter => HorizontalContentAlignment switch
    {
        HorizontalAlignment.Left => TrackPadding + ThumbButton.Width / 2,
        HorizontalAlignment.Right => Bounds.Width - TrackPadding - ThumbButton.Width / 2,
        _ => Bounds.Width / 2
    };

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SelectionModeProperty || change.Property == HorizontalContentAlignmentProperty)
        {
            CancelGesture();
            if (change.Property == HorizontalContentAlignmentProperty && ThumbLayer is not null)
            {
                UpdateDockPadding();
            }
        }
        else if (change.Property == IsKeyboardFocusWithinProperty && keyboardPickerOpen
                 && !IsKeyboardFocusWithin && releaseAnimation is null)
        {
            CancelGesture();
        }

        if (change.Property != CenterBrushProperty && change.Property != LeftBrushProperty && change.Property != RightBrushProperty)
        {
            return;
        }

        if (ThumbButton is not { } thumb)
        {
            return;
        }

        thumb.Background = ChoiceBrush(IsGestureActive && !UsesCenteredThreeChoice ? LauncherChoice : selection);
        UpdateTrackBrush();
    }

    private void UpdateDockPadding()
    {
        ThumbLayer.Margin = LeftChoice.Margin = RightChoice.Margin = HorizontalContentAlignment switch
        {
            HorizontalAlignment.Left => new Thickness(TrackPadding, 0, 0, 0),
            HorizontalAlignment.Right => new Thickness(0, 0, TrackPadding, 0),
            _ => default
        };
    }

    private async void OnPress(object? sender, PointerPressedEventArgs e)
    {
        if (IsGestureActive)
        {
            e.Handled = true;
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        e.PreventGestureRecognition();
        activePointer = e.Pointer;
        pressPosition = e.GetPosition(this);
        ThumbButton.Focus(NavigationMethod.Pointer);
        e.Pointer.Capture(this);
        e.Handled = true;
        await RevealChoicesAsync(keyboard: false);
    }

    private async Task RevealChoicesAsync(bool keyboard)
    {
        keyboardPickerOpen = keyboard;
        IsGestureActive = true;
        pressTimestamp = Stopwatch.GetTimestamp();
        selection = keyboard ? null : LauncherChoice;
        selectionTimestamp = 0;
        double halfCenteredPair = (ThumbButton.Width + CenteredPairSpacing) / 2;
        (leftTarget, rightTarget) = (HorizontalContentAlignment, IsTwoChoice) switch
        {
            (HorizontalAlignment.Left, true) => (0, SideTravel),
            (HorizontalAlignment.Right, true) => (-SideTravel, 0),
            (HorizontalAlignment.Left, false) => (SideTravel, 2 * SideTravel),
            (HorizontalAlignment.Right, false) => (-2 * SideTravel, -SideTravel),
            (_, true) => (-halfCenteredPair, halfCenteredPair),
            _ => (-SideTravel, SideTravel)
        };
        leftOffset.X = leftTarget;
        rightOffset.X = rightTarget;
        double first = Math.Min(0, leftTarget);
        double last = Math.Max(0, rightTarget);
        Track.Width = Math.Min(Bounds.Width, last - first + Track.Height);
        TrackOutline.IsVisible = true;
        LeftChoice.IsVisible = keyboard || LauncherChoice != GamepadButtonSelection.Left;
        RightChoice.IsVisible = keyboard || LauncherChoice != GamepadButtonSelection.Right;
        LeftChoice.Transitions = RightChoice.Transitions = [Transition(OpacityProperty, ChoiceFadeDuration)];
        LeftChoice.Opacity = RightChoice.Opacity = 1;
        UpdateTrackBrush();
        TrackFill.Opacity = BaseWashOpacity;
        if (IsTwoChoice && IsDocked)
        {
            ThumbButton.Background = ChoiceBrush(LauncherChoice);
        }

        if (IsTwoChoice && (keyboard || !IsDocked))
        {
            ThumbLayer.Opacity = 0;
        }

        if (IsTwoChoice && !IsDocked)
        {
            thumbScale.ScaleX = thumbScale.ScaleY = 0.55;
        }

        using CancellationTokenSource cancellation = new();
        revealAnimation = cancellation;
        PickerChoices.Opacity = 0;
        if (keyboard)
        {
            LeftChoice.Focusable = RightChoice.Focusable = true;
            LeftChoice.IsHitTestVisible = RightChoice.IsHitTestVisible = true;
            LeftChoice.Focus(NavigationMethod.Tab);
            ThumbButton.Focusable = false;
            ThumbButton.IsHitTestVisible = false;
        }

        try
        {
            await AnimateValueAsync(PickerChoices, PickerChoices, OpacityProperty, 1, PickerFadeDuration,
                new LinearEasing(), cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (revealAnimation == cancellation)
            {
                revealAnimation = null;
            }
        }
    }

    private void OnMove(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != activePointer)
        {
            return;
        }

        e.PreventGestureRecognition();
        e.Handled = true;
        Point position = e.GetPosition(this);

        if (!IsTwoChoice && IsVerticalCancellation(position))
        {
            return;
        }

        UpdateSelection(position);
    }

    private async void OnRelease(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer != activePointer)
        {
            return;
        }

        Point position = e.GetPosition(this);
        e.PreventGestureRecognition();
        e.Handled = true;
        GamepadButtonSelection? confirmedSelection = IsVerticalCancellation(position) ? null : UpdateSelection(position);
        IPointer pointer = activePointer;
        activePointer = null;
        pointer.Capture(null);
        await FinishGestureAsync(confirmedSelection);
    }

    private async Task FinishGestureAsync(GamepadButtonSelection? choice)
    {
        StopRevealAnimation();
        using CancellationTokenSource cancellation = new();
        releaseAnimation = cancellation;
        try
        {
            bool isQuickTap = !keyboardPickerOpen && selectionTimestamp == 0
                && Stopwatch.GetElapsedTime(pressTimestamp) < QuickTapThreshold;
            if (UsesCenteredThreeChoice && selectionTimestamp != 0)
            {
                TimeSpan remainingSnap = SelectionSnapDuration - Stopwatch.GetElapsedTime(selectionTimestamp);
                if (remainingSnap > TimeSpan.Zero)
                {
                    await Task.Delay(remainingSnap, cancellation.Token);
                }
            }

            TimeSpan retractionDuration = RetractionDuration;
            TimeSpan fadeDuration = PickerFadeDuration;
            TimeSpan fadeDelay;
            if (isQuickTap)
            {
                double travel = Math.Abs(leftTarget) + Math.Abs(rightTarget);
                double revealProgress = Math.Clamp((Math.Abs(leftOffset.X) + Math.Abs(rightOffset.X)) / travel, 0, 1);
                retractionDuration = TimeSpan.FromMilliseconds(Math.Min(
                    RetractionDuration.TotalMilliseconds * revealProgress,
                    QuickTapMaxClosingDuration.TotalMilliseconds));
                fadeDuration = TimeSpan.FromTicks(Math.Min(PickerFadeDuration.Ticks, retractionDuration.Ticks));
                fadeDelay = TimeSpan.Zero;
            }
            else
            {
                TimeSpan overlap = TimeSpan.FromTicks(Math.Clamp(
                    PickerFadeOverlap.Ticks, 0, Math.Min(retractionDuration.Ticks, fadeDuration.Ticks)));
                fadeDelay = retractionDuration - overlap;
            }

            LeftChoice.Transitions = [Transition(OpacityProperty, ChoiceFadeDuration)];
            RightChoice.Transitions = [Transition(OpacityProperty, ChoiceFadeDuration)];
            LeftChoice.Opacity = choice == GamepadButtonSelection.Left ? 1 : 0;
            RightChoice.Opacity = choice == GamepadButtonSelection.Right ? 1 : 0;
            selection = GamepadButtonSelection.Center;
            ThumbButton.Background = CenterBrush;
            ThumbLayer.Opacity = 1;
            thumbScale.ScaleX = thumbScale.ScaleY = 1;
            // Keep the picker until both retraction and fade have actually finished.
            await Task.WhenAll(
                AnimateValueAsync(LeftChoice, leftOffset, TranslateTransform.XProperty, 0, retractionDuration,
                    new CubicEaseOut(), cancellation.Token),
                AnimateValueAsync(RightChoice, rightOffset, TranslateTransform.XProperty, 0, retractionDuration,
                    new CubicEaseOut(), cancellation.Token),
                AnimateValueAsync(ThumbButton, thumbOffset, TranslateTransform.XProperty, 0, retractionDuration,
                    new CubicEaseOut(), cancellation.Token),
                AnimateValueAsync(ThumbIcon, iconRotation, RotateTransform.AngleProperty, 0, retractionDuration,
                    new SineEaseInOut(), cancellation.Token),
                AnimateValueAsync(Track, Track, WidthProperty, Track.Height, retractionDuration,
                    new CubicEaseOut(), cancellation.Token),
                AnimateValueAsync(PickerChoices, PickerChoices, OpacityProperty, 0, fadeDuration,
                    new LinearEasing(), cancellation.Token, fadeDelay));
            cancellation.Token.ThrowIfCancellationRequested();
            releaseAnimation = null;
            ResetGesture();
            if (choice is { } confirmed)
            {
                Confirmed?.Invoke(this, new GamepadButtonConfirmedEventArgs(confirmed));
            }
            else
            {
                Cancelled?.Invoke(this, EventArgs.Empty);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (releaseAnimation == cancellation)
            {
                releaseAnimation = null;
            }
        }
    }

    private static async Task AnimateValueAsync(Visual target, Animatable valueTarget, StyledProperty<double> property,
        double destination, TimeSpan duration, Easing easing, CancellationToken cancellationToken,
        TimeSpan delay = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Capture the displayed value before removing a reveal transition, which exposes its final target.
        double current = valueTarget.GetValue(property);
        Transitions? transitions = valueTarget.Transitions;
        valueTarget.Transitions = null;
        valueTarget.SetValue(property, current);
        try
        {
            if (duration == TimeSpan.Zero && delay == TimeSpan.Zero)
            {
                valueTarget.SetValue(property, destination);
                return;
            }

            Animation animation = new()
            {
                Duration = duration,
                Delay = delay,
                Easing = easing,
                FillMode = FillMode.Forward,
                Children =
                {
                    new KeyFrame { Cue = new Cue(0), Setters = { new Setter(property, current) } },
                    new KeyFrame { Cue = new Cue(1), Setters = { new Setter(property, destination) } }
                }
            };
            // Avalonia resolves transform setters through the owning visual's RenderTransform.
            await animation.RunAsync(target, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            valueTarget.Transitions = transitions;
        }
    }

    private void OnCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (e.Pointer == activePointer)
        {
            CancelGesture();
        }
    }

    private bool IsVerticalCancellation(Point position) => Math.Abs(position.Y - pressPosition.Y) >= VerticalCancelDistance;

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && IsGestureActive)
        {
            e.Handled = true;
            CancelGesture();
        }
        else if (keyboardPickerOpen && e.Key is Key.Left or Key.Right)
        {
            e.Handled = true;
            (e.Key == Key.Left ? LeftChoice : RightChoice).Focus(NavigationMethod.Directional);
        }
    }

    private async void OnThumbClick(object? sender, RoutedEventArgs e)
    {
        if (IsGestureActive)
        {
            return;
        }

        if (IsTwoChoice)
        {
            e.Handled = true;
            await RevealChoicesAsync(keyboard: true);
        }
        else
        {
            Confirmed?.Invoke(this, new GamepadButtonConfirmedEventArgs(GamepadButtonSelection.Center));
        }
    }

    private async void OnChoiceClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (keyboardPickerOpen && releaseAnimation is null)
        {
            await FinishGestureAsync(sender == LeftChoice ? GamepadButtonSelection.Left : GamepadButtonSelection.Right);
        }
    }

    private GamepadButtonSelection? UpdateSelection(Point position)
    {
        GamepadButtonSelection? nextSelection;
        if (UsesCenteredThreeChoice)
        {
            selectionProgress = Math.Clamp((position.X - pressPosition.X) / SideTravel, -1, 1);
            nextSelection = selectionProgress <= -SelectionThreshold ? GamepadButtonSelection.Left
                : selectionProgress >= SelectionThreshold ? GamepadButtonSelection.Right
                : GamepadButtonSelection.Center;
        }
        else
        {
            nextSelection = GetChoiceAt(position);
            if (!IsTwoChoice && nextSelection is null)
            {
                // Keep the last preview while crossing the spacing between docked choices.
                return null;
            }

            selectionProgress = nextSelection switch
            {
                GamepadButtonSelection.Left => -1,
                GamepadButtonSelection.Right => 1,
                _ => 0
            };
        }

        if (nextSelection != selection)
        {
            selection = nextSelection;
            selectionTimestamp = Stopwatch.GetTimestamp();
            if (UsesCenteredThreeChoice)
            {
                double offset = selection switch
                {
                    GamepadButtonSelection.Left => leftTarget,
                    GamepadButtonSelection.Right => rightTarget,
                    _ => 0
                };
                thumbOffset.X = offset;
                iconRotation.Angle = Math.Sign(offset) * SelectionRotationDegrees;
                ThumbButton.Background = ChoiceBrush(selection);
            }
            else
            {
                LeftChoice.Opacity = selection == GamepadButtonSelection.Right ? UnselectedOpacity : 1;
                RightChoice.Opacity = selection == GamepadButtonSelection.Left ? UnselectedOpacity : 1;
            }
        }

        UpdateTrackBrush();
        TrackFill.Opacity = BaseWashOpacity + ExtraWashOpacity * Math.Abs(selectionProgress);
        return nextSelection;
    }

    private GamepadButtonSelection? GetChoiceAt(Point position)
    {
        double x = position.X - LauncherCenter;
        double halfWidth = ThumbButton.Width / 2;
        if (Math.Abs(position.Y - Bounds.Height / 2) > ThumbButton.Height / 2
            || IsVerticalCancellation(position)
            || (IsTwoChoice && !IsDocked && Math.Abs(position.X - pressPosition.X) < ChoiceDragThreshold))
        {
            return null;
        }

        if (Math.Abs(x - leftTarget) <= halfWidth)
        {
            return GamepadButtonSelection.Left;
        }

        if (Math.Abs(x - rightTarget) <= halfWidth)
        {
            return GamepadButtonSelection.Right;
        }

        return !IsTwoChoice && Math.Abs(x) <= halfWidth ? GamepadButtonSelection.Center : null;
    }

    private void UpdateTrackBrush()
    {
        if (!IsGestureActive || !UsesCenteredThreeChoice)
        {
            SetTrackBrush(IsGestureActive ? ChoiceBrush(selection) : CenterBrush);
            return;
        }

        IBrush sideBrush = selectionProgress < 0 ? LeftBrush : RightBrush;
        if (CenterBrush is ISolidColorBrush center && sideBrush is ISolidColorBrush side)
        {
            Color color = Blend(center.Color, side.Color, Math.Abs(selectionProgress));
            if (trackBrush is not ImmutableSolidColorBrush current || current.Color != color || current.Opacity != 1)
            {
                SetTrackBrush(new ImmutableSolidColorBrush(color));
            }
        }
        else
        {
            SetTrackBrush(ChoiceBrush(selection));
        }
    }

    private void SetTrackBrush(IBrush brush)
    {
        if (!ReferenceEquals(trackBrush, brush))
        {
            trackBrush = brush;
            TrackFill.Background = TrackOutline.BorderBrush = brush;
        }
    }

    private void CancelGesture()
    {
        if (IsGestureActive)
        {
            ResetGesture();
            Cancelled?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ResetGesture()
    {
        bool restoreFocus = keyboardPickerOpen && IsKeyboardFocusWithin;
        keyboardPickerOpen = false;
        StopRevealAnimation();
        releaseAnimation?.Cancel();
        releaseAnimation = null;
        IPointer? pointer = activePointer;
        activePointer = null;
        pointer?.Capture(null);
        leftOffset.X = rightOffset.X = leftOffset.Y = rightOffset.Y = thumbOffset.X = 0;
        iconRotation.Angle = 0;
        ThumbButton.Focusable = ThumbButton.IsHitTestVisible = true;
        if (restoreFocus)
        {
            ThumbButton.Focus(NavigationMethod.Tab);
        }

        ThumbLayer.Opacity = 1;
        thumbScale.ScaleX = thumbScale.ScaleY = 1;
        LeftChoice.Focusable = RightChoice.Focusable = false;
        LeftChoice.IsHitTestVisible = RightChoice.IsHitTestVisible = false;
        LeftChoice.IsVisible = RightChoice.IsVisible = false;
        LeftChoice.Transitions = RightChoice.Transitions = null;
        LeftChoice.Opacity = RightChoice.Opacity = 0;
        TrackFill.Opacity = IdleWashOpacity;
        SetTrackBrush(CenterBrush);
        Track.Width = Track.Height;
        TrackOutline.IsVisible = false;
        PickerChoices.Opacity = 1;
        ThumbButton.Background = CenterBrush;
        selection = GamepadButtonSelection.Center;
        selectionProgress = 0;
        IsGestureActive = false;
    }

    private void StopRevealAnimation()
    {
        if (revealAnimation is not { } cancellation)
        {
            return;
        }

        // Preserve the visible fade progress when a release reverses a partly opened picker.
        double opacity = PickerChoices.Opacity;
        PickerChoices.Opacity = opacity;
        revealAnimation = null;
        cancellation.Cancel();
    }

    private IBrush ChoiceBrush(GamepadButtonSelection? choice) => choice switch
    {
        GamepadButtonSelection.Left => LeftBrush,
        GamepadButtonSelection.Right => RightBrush,
        _ => CenterBrush
    };

    private static Color Blend(Color from, Color to, double amount) => Color.FromRgb(
        (byte)Math.Round(from.R + (to.R - from.R) * amount),
        (byte)Math.Round(from.G + (to.G - from.G) * amount),
        (byte)Math.Round(from.B + (to.B - from.B) * amount));

    private static Transitions PositionTransitions(TimeSpan duration) =>
    [
        Transition(TranslateTransform.XProperty, duration),
        Transition(TranslateTransform.YProperty, duration)
    ];

    private static BrushTransition TrackColorTransition(AvaloniaProperty property) => new()
    {
        Property = property,
        Duration = TrackColorFadeDuration,
        Easing = new SineEaseInOut()
    };

    private static DoubleTransition Transition(AvaloniaProperty property, TimeSpan duration) => new()
    {
        Property = property,
        Duration = duration,
        Easing = new CubicEaseOut()
    };
}
