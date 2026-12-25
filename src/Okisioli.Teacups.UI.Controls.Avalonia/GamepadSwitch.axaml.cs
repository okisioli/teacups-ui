using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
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
/// <remarks>Dragging past a horizontal end keeps that side selected. Releasing above or below the track cancels.</remarks>
public partial class GamepadSwitch : UserControl
{
    private const double DragThreshold = 8;
    private const double PressPreviewTravel = 0.30;

    public static readonly StyledProperty<bool> IsCheckedProperty =
        AvaloniaProperty.Register<GamepadSwitch, bool>(nameof(IsChecked), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<TimeSpan> PressAnimationDurationProperty =
        AvaloniaProperty.Register<GamepadSwitch, TimeSpan>(nameof(PressAnimationDuration), TimeSpan.FromMilliseconds(350),
            validate: static duration => duration >= TimeSpan.Zero);

    public static readonly StyledProperty<double> PressPreviewTintProperty =
        AvaloniaProperty.Register<GamepadSwitch, double>(nameof(PressPreviewTint), 0.5,
            validate: static tint => tint is >= 0 and <= 1);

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

    private static readonly AttachedProperty<double> RightBrushWeightProperty =
        AvaloniaProperty.RegisterAttached<GamepadSwitch, Border, double>("RightBrushWeight");

    private readonly TranslateTransform thumbOffset;
    private readonly DoubleTransition thumbPositionTransition = GamepadTransitions.ThumbSnapTransition();
    private readonly DoubleTransition tintTransition = new()
    {
        Property = RightBrushWeightProperty,
        Duration = GamepadTransitions.TrackColorDuration,
        Easing = new SineEaseInOut()
    };
    private IPointer? activePointer;
    private Point pressPosition;
    private bool hasDragged;
    private bool isWithinTrackHeight;
    private bool? preview;

    public GamepadSwitch()
    {
        InitializeComponent();
        thumbOffset = (TranslateTransform)ThumbButton.RenderTransform!;
        UpdateVisuals();
        UpdateBrushes();

        thumbOffset.Transitions = [thumbPositionTransition];
        TrackFill.Transitions = [tintTransition];
        TrackFill.PropertyChanged += (_, change) =>
        {
            if (change.Property == RightBrushWeightProperty)
            {
                UpdateBrushes();
            }
        };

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

    /// <summary>Gets or sets the duration of the color fade and thumb movement while pressed. Defaults to 350 ms.</summary>
    public TimeSpan PressAnimationDuration
    {
        get => GetValue(PressAnimationDurationProperty);
        set => SetValue(PressAnimationDurationProperty, value);
    }

    /// <summary>
    /// Gets or sets the target color's contribution to the press preview, from 0 to 1. Defaults to 0.5.
    /// </summary>
    public double PressPreviewTint
    {
        get => GetValue(PressPreviewTintProperty);
        set => SetValue(PressPreviewTintProperty, value);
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
        else if (change.Property == LeftBrushProperty || change.Property == RightBrushProperty)
        {
            UpdateBrushes();
        }
        else if (change.Property == LeftIconBrushProperty || change.Property == RightIconBrushProperty
                 || change.Property == LeftIconGeometryProperty || change.Property == RightIconGeometryProperty
                 || change.Property == IconGeometryProperty || change.Property == PressAnimationDurationProperty
                 || change.Property == PressPreviewTintProperty)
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
        isWithinTrackHeight = true;
        ThumbButton.Focus(NavigationMethod.Pointer);
        e.Pointer.Capture(SwitchTrack);
        UpdateVisuals();
    }

    private void OnMove(object? sender, PointerEventArgs e)
    {
        if (e.Pointer != activePointer)
        {
            return;
        }

        e.PreventGestureRecognition();
        e.Handled = true;
        UpdatePointerPosition(e.GetPosition(SwitchTrack));
        UpdateVisuals();
    }

    private void OnRelease(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer != activePointer)
        {
            return;
        }

        e.PreventGestureRecognition();
        e.Handled = true;
        UpdatePointerPosition(e.GetPosition(SwitchTrack));
        if (isWithinTrackHeight)
        {
            SetCurrentValue(IsCheckedProperty, preview ?? !IsChecked);
        }

        EndGesture();
    }

    private void UpdatePointerPosition(Point position)
    {
        Size trackSize = SwitchTrack.Bounds.Size;
        isWithinTrackHeight = position.Y >= 0 && position.Y <= trackSize.Height;
        hasDragged |= Math.Abs(position.X - pressPosition.X) >= DragThreshold || position.X < 0 || position.X > trackSize.Width;
        double midpoint = trackSize.Width / 2;
        preview = null;
        if (isWithinTrackHeight && hasDragged)
        {
            preview = position.X == midpoint ? IsChecked : position.X > midpoint;
        }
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
        isWithinTrackHeight = false;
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
        bool isPressed = activePointer is not null;
        bool showPressPreview = isPressed && isWithinTrackHeight;
        double halfTravel = (SwitchTrack.Width - SwitchTrack.Height) / 2;
        double offset = right ? halfTravel : -halfTravel;
        if (showPressPreview && right == IsChecked)
        {
            double towardOtherStop = right ? -2 * halfTravel : 2 * halfTravel;
            offset += towardOtherStop * PressPreviewTravel;
        }

        TimeSpan pressDuration = PressAnimationDuration;
        thumbPositionTransition.Duration = isPressed && right == IsChecked
            ? pressDuration
            : GamepadTransitions.SelectionSnapDuration;
        thumbOffset.X = offset;
        ThumbIcon.Fill = right ? RightIconBrush : LeftIconBrush;
        ThumbIcon.Data = (right ? RightIconGeometry : LeftIconGeometry) ?? IconGeometry;

        double targetTint = showPressPreview ? PressPreviewTint : 0;
        tintTransition.Duration = isPressed ? pressDuration : GamepadTransitions.TrackColorDuration;
        TrackFill.SetValue(RightBrushWeightProperty, IsChecked ? 1 - targetTint : targetTint);
    }

    private void UpdateBrushes()
    {
        double weight = TrackFill.GetValue(RightBrushWeightProperty);
        IBrush brush = weight switch
        {
            <= 0 => LeftBrush,
            >= 1 => RightBrush,
            _ => BlendBrushes(LeftBrush, RightBrush, weight)
        };
        ThumbButton.Background = TrackFill.Background = TrackOutline.BorderBrush = brush;
    }

    private static IBrush BlendBrushes(IBrush left, IBrush right, double weight)
    {
        if (left is ISolidColorBrush start && right is ISolidColorBrush end)
        {
            byte Mix(byte from, byte to) => (byte)Math.Round(double.Lerp(from, to, weight));
            Color color = Color.FromArgb(Mix(start.Color.A, end.Color.A), Mix(start.Color.R, end.Color.R),
                Mix(start.Color.G, end.Color.G), Mix(start.Color.B, end.Color.B));
            return new ImmutableSolidColorBrush(color, double.Lerp(start.Opacity, end.Opacity, weight));
        }

        var area = new RectangleGeometry(new Rect(0, 0, 1, 1));
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing { Geometry = area, Brush = left });
        var overlay = new DrawingGroup { Opacity = weight };
        overlay.Children.Add(new GeometryDrawing { Geometry = area, Brush = right });
        drawing.Children.Add(overlay);
        return new DrawingBrush(drawing) { Stretch = Stretch.Fill };
    }
}
