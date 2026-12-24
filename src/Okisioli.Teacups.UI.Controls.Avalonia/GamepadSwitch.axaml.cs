using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Okisioli.Teacups.UI.Controls.Avalonia;

/// <summary>
/// A two-position switch that flips on tap or keyboard activation and snaps to either side on drag.
/// </summary>
public partial class GamepadSwitch : UserControl
{
    private const double DragThreshold = 8;
    private const double VerticalCancelDistance = 72;
    private static readonly TimeSpan PressFadeDuration = TimeSpan.FromSeconds(1);

    public static readonly StyledProperty<bool> IsCheckedProperty =
        AvaloniaProperty.Register<GamepadSwitch, bool>(nameof(IsChecked), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<IBrush> LeftBrushProperty =
        AvaloniaProperty.Register<GamepadSwitch, IBrush>(nameof(LeftBrush), new ImmutableSolidColorBrush(Color.Parse("#757575")));

    public static readonly StyledProperty<IBrush> RightBrushProperty =
        AvaloniaProperty.Register<GamepadSwitch, IBrush>(nameof(RightBrush), new ImmutableSolidColorBrush(Color.Parse("#0088CC")));

    public static readonly StyledProperty<IBrush> LeftIconBrushProperty =
        AvaloniaProperty.Register<GamepadSwitch, IBrush>(nameof(LeftIconBrush), Brushes.White);

    public static readonly StyledProperty<IBrush> RightIconBrushProperty =
        AvaloniaProperty.Register<GamepadSwitch, IBrush>(nameof(RightIconBrush), Brushes.White);

    public static readonly StyledProperty<Geometry?> IconGeometryProperty =
        AvaloniaProperty.Register<GamepadSwitch, Geometry?>(nameof(IconGeometry));

    public static readonly StyledProperty<Geometry?> LeftIconGeometryProperty =
        AvaloniaProperty.Register<GamepadSwitch, Geometry?>(nameof(LeftIconGeometry));

    public static readonly StyledProperty<Geometry?> RightIconGeometryProperty =
        AvaloniaProperty.Register<GamepadSwitch, Geometry?>(nameof(RightIconGeometry));

    private readonly TranslateTransform thumbOffset;
    private readonly BrushTransition thumbColorTransition = GamepadTransitions.ThumbColorTransition();
    private readonly BrushTransition trackFillTransition = GamepadTransitions.TrackColorTransition(Border.BackgroundProperty);
    private readonly BrushTransition trackOutlineTransition = GamepadTransitions.TrackColorTransition(Border.BorderBrushProperty);
    private IPointer? activePointer;
    private Point pressPosition;
    private bool hasDragged;
    private bool stayedWithinTapHeight;
    private bool? preview;

    public GamepadSwitch()
    {
        InitializeComponent();
        thumbOffset = (TranslateTransform)ThumbButton.RenderTransform!;
        UpdateVisuals();

        thumbOffset.Transitions = GamepadTransitions.SnapTransitions();
        ThumbButton.Transitions = [thumbColorTransition];
        TrackFill.Transitions = [trackFillTransition];
        TrackOutline.Transitions = [trackOutlineTransition];

        SwitchTrack.AddHandler(PointerPressedEvent, OnPress, RoutingStrategies.Tunnel);
        SwitchTrack.PointerMoved += OnMove;
        SwitchTrack.PointerReleased += OnRelease;
        SwitchTrack.PointerCaptureLost += OnCaptureLost;
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        DetachedFromVisualTree += (_, _) => EndGesture();
    }

    /// <summary>Gets or sets the switch value. False is left and true is right.</summary>
    public bool IsChecked
    {
        get => GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    /// <summary>Gets or sets the thumb and track color for the left state.</summary>
    public IBrush LeftBrush
    {
        get => GetValue(LeftBrushProperty);
        set => SetValue(LeftBrushProperty, value);
    }

    /// <summary>Gets or sets the thumb and track color for the right state.</summary>
    public IBrush RightBrush
    {
        get => GetValue(RightBrushProperty);
        set => SetValue(RightBrushProperty, value);
    }

    /// <summary>Gets or sets the icon color for the left state.</summary>
    public IBrush LeftIconBrush
    {
        get => GetValue(LeftIconBrushProperty);
        set => SetValue(LeftIconBrushProperty, value);
    }

    /// <summary>Gets or sets the icon color for the right state.</summary>
    public IBrush RightIconBrush
    {
        get => GetValue(RightIconBrushProperty);
        set => SetValue(RightIconBrushProperty, value);
    }

    /// <summary>Gets or sets the optional fallback icon for both states.</summary>
    public Geometry? IconGeometry
    {
        get => GetValue(IconGeometryProperty);
        set => SetValue(IconGeometryProperty, value);
    }

    /// <summary>Gets or sets the optional icon for the left state.</summary>
    public Geometry? LeftIconGeometry
    {
        get => GetValue(LeftIconGeometryProperty);
        set => SetValue(LeftIconGeometryProperty, value);
    }

    /// <summary>Gets or sets the optional icon for the right state.</summary>
    public Geometry? RightIconGeometry
    {
        get => GetValue(RightIconGeometryProperty);
        set => SetValue(RightIconGeometryProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (thumbOffset is null)
        {
            return;
        }

        if (change.Property == IsCheckedProperty || (change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled))
        {
            EndGesture();
        }
        else if (change.Property == LeftBrushProperty || change.Property == RightBrushProperty
                 || change.Property == LeftIconBrushProperty || change.Property == RightIconBrushProperty
                 || change.Property == LeftIconGeometryProperty || change.Property == RightIconGeometryProperty
                 || change.Property == IconGeometryProperty)
        {
            UpdateVisuals();
        }
    }

    private void OnPress(object? sender, PointerPressedEventArgs e)
    {
        if (!IsEffectivelyEnabled || !e.GetCurrentPoint(SwitchTrack).Properties.IsLeftButtonPressed)
        {
            return;
        }

        e.Handled = true;
        if (activePointer is not null)
        {
            return;
        }

        e.PreventGestureRecognition();
        activePointer = e.Pointer;
        pressPosition = e.GetPosition(SwitchTrack);
        hasDragged = false;
        stayedWithinTapHeight = true;
        ThumbButton.Focus(NavigationMethod.Pointer);
        e.Pointer.Capture(SwitchTrack);
        UpdateColors();
    }

    private void OnMove(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != activePointer)
        {
            return;
        }

        e.PreventGestureRecognition();
        e.Handled = true;
        var target = GetDragTarget(e.GetPosition(SwitchTrack));
        if (preview != target)
        {
            preview = target;
            UpdateVisuals();
        }
        else
        {
            UpdateColors();
        }
    }

    private void OnRelease(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer != activePointer)
        {
            return;
        }

        e.PreventGestureRecognition();
        e.Handled = true;
        Point position = e.GetPosition(SwitchTrack);
        var target = GetDragTarget(position);
        if (!hasDragged && stayedWithinTapHeight && new Rect(SwitchTrack.Bounds.Size).Contains(position))
        {
            target = !IsChecked;
        }

        if (target is bool nextValue)
        {
            SetCurrentValue(IsCheckedProperty, nextValue);
        }

        EndGesture();
    }

    private bool? GetDragTarget(Point position)
    {
        Vector travel = position - pressPosition;
        hasDragged |= Math.Abs(travel.X) >= DragThreshold;
        stayedWithinTapHeight &= Math.Abs(travel.Y) < DragThreshold;

        if (!hasDragged || Math.Abs(travel.Y) >= VerticalCancelDistance)
        {
            return null;
        }

        double midpoint = SwitchTrack.Bounds.Width / 2;
        return position.X == midpoint ? IsChecked : position.X > midpoint;
    }

    private void OnCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (e.Pointer == activePointer)
        {
            EndGesture();
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && activePointer is not null)
        {
            e.Handled = true;
            EndGesture();
        }
        else if (e.Key is Key.Left or Key.Right)
        {
            e.Handled = true;
            SetCurrentValue(IsCheckedProperty, e.Key == Key.Right);
            EndGesture();
        }
    }

    private void EndGesture()
    {
        IPointer? pointer = activePointer;
        activePointer = null;
        preview = null;
        if (pointer is not null && pointer.Captured == SwitchTrack)
        {
            pointer.Capture(null);
        }

        UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        bool right = preview ?? IsChecked;
        double offset = (SwitchTrack.Width - SwitchTrack.Height) / 2;
        thumbOffset.X = right ? offset : -offset;
        ThumbIcon.Fill = right ? RightIconBrush : LeftIconBrush;
        ThumbIcon.Data = (right ? RightIconGeometry : LeftIconGeometry) ?? IconGeometry;
        UpdateColors();
    }

    private void UpdateColors()
    {
        bool showPressPreview = activePointer is not null && !hasDragged && stayedWithinTapHeight;
        bool right = showPressPreview ? !IsChecked : preview ?? IsChecked;
        IBrush brush = right ? RightBrush : LeftBrush;
        thumbColorTransition.Duration = showPressPreview ? PressFadeDuration : GamepadTransitions.ThumbColorDuration;
        trackFillTransition.Duration = showPressPreview ? PressFadeDuration : GamepadTransitions.TrackColorDuration;
        trackOutlineTransition.Duration = trackFillTransition.Duration;
        ThumbButton.Background = TrackFill.Background = TrackOutline.BorderBrush = brush;
    }
}
