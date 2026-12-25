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
using static Okisioli.Teacups.UI.Controls.Avalonia.GamepadTransitions;

namespace Okisioli.Teacups.UI.Controls.Avalonia;

/// <summary>
/// A button that reveals two or three choices for a horizontal drag.
/// </summary>
/// <remarks>
/// Dragging up or down and releasing cancels the gesture. Moving back before releasing resumes selection.
/// Dragging horizontally past an outer choice keeps that choice selected.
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
    private static readonly TimeSpan IconFadeDuration = TimeSpan.FromMilliseconds(40);
    private static readonly IBrush UnselectedTwoChoiceBrush = Brushes.Gray;
    private static readonly TimeSpan IconRotationDuration =
        TimeSpan.FromMilliseconds(SelectionSnapDuration.TotalMilliseconds / IconRotationSpeedMultiplier);

    public static readonly StyledProperty<IBrush> CenterBrushProperty =
        AvaloniaProperty.Register<GamepadButton, IBrush>(nameof(CenterBrush), new ImmutableSolidColorBrush(Color.Parse("#00FA9A")));

    public static readonly StyledProperty<IBrush> LeftBrushProperty =
        AvaloniaProperty.Register<GamepadButton, IBrush>(nameof(LeftBrush), new ImmutableSolidColorBrush(Color.Parse("#F44336")));

    public static readonly StyledProperty<IBrush> RightBrushProperty =
        AvaloniaProperty.Register<GamepadButton, IBrush>(nameof(RightBrush), new ImmutableSolidColorBrush(Color.Parse("#0088CC")));

    public static readonly StyledProperty<IBrush> CenterIconBrushProperty =
        AvaloniaProperty.Register<GamepadButton, IBrush>(nameof(CenterIconBrush), Brushes.Black);

    public static readonly StyledProperty<IBrush> LeftIconBrushProperty =
        AvaloniaProperty.Register<GamepadButton, IBrush>(nameof(LeftIconBrush), Brushes.White);

    public static readonly StyledProperty<IBrush> RightIconBrushProperty =
        AvaloniaProperty.Register<GamepadButton, IBrush>(nameof(RightIconBrush), Brushes.White);

    public static readonly StyledProperty<Geometry?> IconGeometryProperty =
        AvaloniaProperty.Register<GamepadButton, Geometry?>(nameof(IconGeometry));

    public static readonly StyledProperty<Geometry?> LeftIconGeometryProperty =
        AvaloniaProperty.Register<GamepadButton, Geometry?>(nameof(LeftIconGeometry));

    public static readonly StyledProperty<Geometry?> CenterIconGeometryProperty =
        AvaloniaProperty.Register<GamepadButton, Geometry?>(nameof(CenterIconGeometry));

    public static readonly StyledProperty<Geometry?> RightIconGeometryProperty =
        AvaloniaProperty.Register<GamepadButton, Geometry?>(nameof(RightIconGeometry));

    public static readonly StyledProperty<bool> RotateProperty =
        AvaloniaProperty.Register<GamepadButton, bool>(nameof(Rotate), true);

    public static readonly StyledProperty<bool> ShowAllChoiceIconsProperty =
        AvaloniaProperty.Register<GamepadButton, bool>(nameof(ShowAllChoiceIcons));

    public static readonly StyledProperty<GamepadButtonSelectionMode> SelectionModeProperty =
        AvaloniaProperty.Register<GamepadButton, GamepadButtonSelectionMode>(nameof(SelectionMode),
            GamepadButtonSelectionMode.ThreeChoice);

    public static readonly DirectProperty<GamepadButton, bool> IsGestureActiveProperty =
        AvaloniaProperty.RegisterDirect<GamepadButton, bool>(nameof(IsGestureActive), control => control.IsGestureActive);

    private readonly TranslateTransform leftOffset;
    private readonly TranslateTransform rightOffset;
    private readonly TranslateTransform thumbOffset;
    private readonly RotateTransform iconRotation;
    private readonly Geometry defaultIconGeometry;
    private readonly ScaleTransform thumbScale;
    private IPointer? activePointer;
    private Point pressPosition;
    private GamepadButtonSelection? selection;
    private GamepadButtonSelection? thumbIconChoice;
    private IBrush? trackBrush;
    private double leftTarget;
    private double rightTarget;
    private long pressTimestamp;
    private long selectionTimestamp;
    private CancellationTokenSource? revealAnimation;
    private CancellationTokenSource? releaseAnimation;
    private CancellationTokenSource? iconFadeAnimation;
    private bool isGestureActive;
    private bool keyboardPickerOpen;

    static GamepadButton()
    {
        HorizontalContentAlignmentProperty.OverrideDefaultValue<GamepadButton>(HorizontalAlignment.Center);
    }

    public GamepadButton()
    {
        InitializeComponent();
        leftOffset = (TranslateTransform)LeftChoice.RenderTransform!;
        rightOffset = (TranslateTransform)RightChoice.RenderTransform!;
        iconRotation = (RotateTransform)ThumbIcon.RenderTransform!;
        defaultIconGeometry = (Geometry)Resources["ChoiceGlyph"]!;
        thumbOffset = (TranslateTransform)ThumbButton.RenderTransform!;
        thumbScale = (ScaleTransform)ThumbLayer.RenderTransform!;
        TrackFill.Opacity = IdleWashOpacity;
        SetTrackBrush(CenterBrush);
        UpdateDockPadding();
        ThumbButton.Background = CenterBrush;
        UpdateIconGeometries();
        ThumbIcon.Fill = CenterIconBrush;
        ThumbButton.Transitions = [ThumbColorTransition()];
        ThumbLayer.Transitions = [Transition(OpacityProperty, RevealDuration)];
        thumbScale.Transitions =
        [
            Transition(ScaleTransform.ScaleXProperty, RevealDuration),
            Transition(ScaleTransform.ScaleYProperty, RevealDuration)
        ];
        leftOffset.Transitions = PositionTransitions(RevealDuration);
        rightOffset.Transitions = PositionTransitions(RevealDuration);
        thumbOffset.Transitions = [ThumbSnapTransition()];
        UpdateIconRotation();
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

    /// <summary>Gets or sets the center choice icon brush. Defaults to black.</summary>
    public IBrush CenterIconBrush
    {
        get => GetValue(CenterIconBrushProperty);
        set => SetValue(CenterIconBrushProperty, value);
    }

    /// <summary>Gets or sets the left choice icon brush. Defaults to white.</summary>
    public IBrush LeftIconBrush
    {
        get => GetValue(LeftIconBrushProperty);
        set => SetValue(LeftIconBrushProperty, value);
    }

    /// <summary>Gets or sets the right choice icon brush. Defaults to white.</summary>
    public IBrush RightIconBrush
    {
        get => GetValue(RightIconBrushProperty);
        set => SetValue(RightIconBrushProperty, value);
    }

    /// <summary>Gets or sets the resting icon and shared fallback. Null or empty uses the built-in plus.</summary>
    public Geometry? IconGeometry
    {
        get => GetValue(IconGeometryProperty);
        set => SetValue(IconGeometryProperty, value);
    }

    /// <summary>Gets or sets the left choice icon. Null or empty uses the shared icon.</summary>
    public Geometry? LeftIconGeometry
    {
        get => GetValue(LeftIconGeometryProperty);
        set => SetValue(LeftIconGeometryProperty, value);
    }

    /// <summary>Gets or sets the active center icon in three-choice mode. Null or empty uses the shared icon.</summary>
    public Geometry? CenterIconGeometry
    {
        get => GetValue(CenterIconGeometryProperty);
        set => SetValue(CenterIconGeometryProperty, value);
    }

    /// <summary>Gets or sets the right choice icon. Null or empty uses the shared icon.</summary>
    public Geometry? RightIconGeometry
    {
        get => GetValue(RightIconGeometryProperty);
        set => SetValue(RightIconGeometryProperty, value);
    }

    /// <summary>Gets or sets whether the icon rotates when snapping. Defaults to true. When false, the icon fades.</summary>
    public bool Rotate
    {
        get => GetValue(RotateProperty);
        set => SetValue(RotateProperty, value);
    }

    /// <summary>Gets or sets whether every choice displays its icon while the picker is open.</summary>
    public bool ShowAllChoiceIcons
    {
        get => GetValue(ShowAllChoiceIconsProperty);
        set => SetValue(ShowAllChoiceIconsProperty, value);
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

        if (ThumbButton is null || defaultIconGeometry is null)
        {
            return;
        }

        if (change.Property == CenterBrushProperty || change.Property == LeftBrushProperty || change.Property == RightBrushProperty)
        {
            ThumbButton.Background = IsGestureActive ? PickerBrush(selection) : CenterBrush;
            UpdateTrackBrush();
        }
        else if (change.Property == CenterIconBrushProperty || change.Property == LeftIconBrushProperty
                 || change.Property == RightIconBrushProperty)
        {
            ThumbIcon.Fill = ChoiceIconBrush(thumbIconChoice);
        }
        else if (change.Property == IconGeometryProperty || change.Property == LeftIconGeometryProperty
                 || change.Property == CenterIconGeometryProperty || change.Property == RightIconGeometryProperty)
        {
            UpdateIconGeometries();
        }
        else if (change.Property == RotateProperty)
        {
            UpdateIconRotation();
        }
    }

    private void UpdateDockPadding()
    {
        Thickness padding = HorizontalContentAlignment switch
        {
            HorizontalAlignment.Left => new Thickness(TrackPadding, 0, 0, 0),
            HorizontalAlignment.Right => new Thickness(0, 0, TrackPadding, 0),
            _ => default
        };
        ThumbLayer.Margin = CenterChoiceBackdrop.Margin = LeftChoice.Margin = RightChoice.Margin = padding;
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
        // Keep the choices in place underneath the moving thumb, including the anchored choice.
        CenterChoiceBackdrop.IsVisible = !IsTwoChoice && (IsDocked || ShowAllChoiceIcons);
        LeftChoice.IsVisible = RightChoice.IsVisible = true;
        LeftChoice.Transitions = RightChoice.Transitions = [Transition(OpacityProperty, ChoiceFadeDuration)];
        LeftChoice.Opacity = RightChoice.Opacity = 1;
        if (IsTwoChoice)
        {
            // The picker starts with its active colors, without animating from the resting brush.
            var fillTransitions = TrackFill.Transitions;
            var outlineTransitions = TrackOutline.Transitions;
            var thumbTransitions = ThumbButton.Transitions;
            TrackFill.Transitions = TrackOutline.Transitions = ThumbButton.Transitions = null;
            UpdateTrackBrush();
            ThumbButton.Background = PickerBrush(selection);
            TrackFill.Transitions = fillTransitions;
            TrackOutline.Transitions = outlineTransitions;
            ThumbButton.Transitions = thumbTransitions;

            if (selection is null)
            {
                ThumbIcon.IsVisible = false;
                ThumbLayer.Opacity = 0;
            }
        }
        else
        {
            UpdateTrackBrush();
            ThumbButton.Background = ChoiceBrush(selection);
        }

        TrackFill.Opacity = BaseWashOpacity;
        UpdateThumbIcon(selection);

        if (IsTwoChoice && !IsDocked)
        {
            thumbScale.ScaleX = thumbScale.ScaleY = 0.55;
        }

        using CancellationTokenSource cancellation = new();
        revealAnimation = cancellation;
        PickerChoices.Opacity = 0;
        if (keyboard)
        {
            ThumbIcon.IsVisible = false;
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
            if (!keyboardPickerOpen && choice is not null && selectionTimestamp != 0)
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
            Task thumbIconFade = TransitionThumbIconAsync(null, retractionDuration,
                fade: thumbOffset.X != 0 || ThumbIcon.Data != ChoiceIconGeometry(null));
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
                thumbIconFade,
                Rotate
                    ? AnimateValueAsync(ThumbIcon, iconRotation, RotateTransform.AngleProperty, 0, retractionDuration,
                        new SineEaseInOut(), cancellation.Token)
                    : Task.CompletedTask,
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
            double progress = (position.X - pressPosition.X) / SideTravel;
            nextSelection = progress <= -SelectionThreshold ? GamepadButtonSelection.Left
                : progress >= SelectionThreshold ? GamepadButtonSelection.Right
                : GamepadButtonSelection.Center;
        }
        else
        {
            nextSelection = GetChoiceAt(position);
            if (nextSelection is null)
            {
                // Keep the last preview across the gap while leaving it unselectable.
                return null;
            }
        }

        if (nextSelection != selection)
        {
            selection = nextSelection;
            selectionTimestamp = Stopwatch.GetTimestamp();
            double offset = selection switch
            {
                GamepadButtonSelection.Left => leftTarget,
                GamepadButtonSelection.Right => rightTarget,
                _ => 0
            };
            thumbOffset.X = offset;
            if (Rotate)
            {
                double rotationSteps = IsTwoChoice ? Math.Sign(offset) : offset / SideTravel;
                iconRotation.Angle = rotationSteps * SelectionRotationDegrees;
            }

            var choice = selection ?? LauncherChoice;
            ThumbButton.Background = ChoiceBrush(choice);
            if (IsTwoChoice)
            {
                ThumbIcon.IsVisible = true;
                if (!IsDocked)
                {
                    ThumbLayer.Opacity = 1;
                    thumbScale.ScaleX = thumbScale.ScaleY = 1;
                }
            }

            _ = TransitionThumbIconAsync(choice, SelectionSnapDuration);

            if (!UsesCenteredThreeChoice)
            {
                LeftChoice.Opacity = selection == GamepadButtonSelection.Right ? UnselectedOpacity : 1;
                RightChoice.Opacity = selection == GamepadButtonSelection.Left ? UnselectedOpacity : 1;
            }
        }

        UpdateTrackBrush();
        TrackFill.Opacity = selection is GamepadButtonSelection.Left or GamepadButtonSelection.Right
            ? BaseWashOpacity + ExtraWashOpacity : BaseWashOpacity;
        return nextSelection;
    }

    private GamepadButtonSelection? GetChoiceAt(Point position)
    {
        // Treat horizontal overflow as staying on the outermost choice.
        double x = Math.Clamp(position.X - LauncherCenter, Math.Min(0, leftTarget), Math.Max(0, rightTarget));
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

    private void UpdateTrackBrush() => SetTrackBrush(IsGestureActive ? PickerBrush(selection) : CenterBrush);

    private IBrush PickerBrush(GamepadButtonSelection? choice) =>
        IsTwoChoice && choice is null ? UnselectedTwoChoiceBrush : ChoiceBrush(choice);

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
        StopIconFade();
        ThumbIcon.Opacity = 1;
        ThumbIcon.IsVisible = true;
        CenterChoiceBackdrop.IsVisible = false;
        LeftChoice.Transitions = RightChoice.Transitions = null;
        LeftChoice.Opacity = RightChoice.Opacity = 0;
        TrackFill.Opacity = IdleWashOpacity;
        SetTrackBrush(CenterBrush);
        Track.Width = Track.Height;
        TrackOutline.IsVisible = false;
        PickerChoices.Opacity = 1;
        ThumbButton.Background = CenterBrush;
        UpdateThumbIcon(null);
        selection = GamepadButtonSelection.Center;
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

    private void UpdateIconRotation()
    {
        iconRotation.Transitions = Rotate
            ? [new DoubleTransition
                {
                    Property = RotateTransform.AngleProperty,
                    Duration = IconRotationDuration,
                    Easing = new SineEaseInOut()
                }]
            : null;
        if (!Rotate)
        {
            iconRotation.Angle = 0;
        }
    }

    private Task TransitionThumbIconAsync(GamepadButtonSelection? choice, TimeSpan duration, bool fade = true)
    {
        StopIconFade();
        if (Rotate || !fade || !ThumbIcon.IsVisible || duration == TimeSpan.Zero)
        {
            UpdateThumbIcon(choice);
            ThumbIcon.Opacity = 1;
            return Task.CompletedTask;
        }

        return FadeThumbIconAsync(choice, duration);
    }

    private async Task FadeThumbIconAsync(GamepadButtonSelection? choice, TimeSpan duration)
    {
        using CancellationTokenSource cancellation = new();
        iconFadeAnimation = cancellation;
        TimeSpan fadeDuration = TimeSpan.FromTicks(Math.Min(IconFadeDuration.Ticks, duration.Ticks / 2));
        try
        {
            await AnimateValueAsync(ThumbIcon, ThumbIcon, OpacityProperty, 0, fadeDuration,
                new LinearEasing(), cancellation.Token);
            ThumbIcon.Opacity = 0;
            UpdateThumbIcon(choice);

            TimeSpan delay = duration - 2 * fadeDuration;
            await AnimateValueAsync(ThumbIcon, ThumbIcon, OpacityProperty, 1, fadeDuration,
                new LinearEasing(), cancellation.Token, delay);
            ThumbIcon.Opacity = 1;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            if (iconFadeAnimation == cancellation)
            {
                iconFadeAnimation = null;
            }
        }
    }

    private void StopIconFade()
    {
        if (iconFadeAnimation is not { } cancellation)
        {
            return;
        }

        double opacity = ThumbIcon.Opacity;
        iconFadeAnimation = null;
        cancellation.Cancel();
        ThumbIcon.Opacity = opacity;
    }

    private void UpdateThumbIcon(GamepadButtonSelection? choice)
    {
        thumbIconChoice = choice;
        ThumbIcon.Fill = ChoiceIconBrush(choice);
        ThumbIcon.Data = ChoiceIconGeometry(choice);
    }

    private void UpdateIconGeometries()
    {
        ThumbIcon.Data = ChoiceIconGeometry(thumbIconChoice);
        CenterChoiceIcon.Data = ChoiceIconGeometry(GamepadButtonSelection.Center);
        LeftChoiceIcon.Data = ChoiceIconGeometry(GamepadButtonSelection.Left);
        RightChoiceIcon.Data = ChoiceIconGeometry(GamepadButtonSelection.Right);
    }

    private Geometry ChoiceIconGeometry(GamepadButtonSelection? choice)
    {
        Geometry? choiceGeometry = choice switch
        {
            GamepadButtonSelection.Left => LeftIconGeometry,
            GamepadButtonSelection.Right => RightIconGeometry,
            GamepadButtonSelection.Center when !IsTwoChoice => CenterIconGeometry,
            _ => null
        };

        return NonEmptyGeometry(choiceGeometry) ?? NonEmptyGeometry(IconGeometry) ?? defaultIconGeometry;
    }

    private static Geometry? NonEmptyGeometry(Geometry? geometry) =>
        geometry is not null && geometry.Bounds.Size != default ? geometry : null;

    private IBrush ChoiceIconBrush(GamepadButtonSelection? choice) => choice switch
    {
        GamepadButtonSelection.Left => LeftIconBrush,
        GamepadButtonSelection.Right => RightIconBrush,
        _ => CenterIconBrush
    };

    private IBrush ChoiceBrush(GamepadButtonSelection? choice) => choice switch
    {
        GamepadButtonSelection.Left => LeftBrush,
        GamepadButtonSelection.Right => RightBrush,
        _ => CenterBrush
    };
}
