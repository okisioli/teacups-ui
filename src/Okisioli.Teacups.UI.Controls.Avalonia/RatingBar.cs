using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Metadata;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Okisioli.Teacups.UI.Controls.Avalonia;

/// <summary>
/// Lets the user select a rating from one to a configurable maximum.
/// </summary>
/// <remarks>
/// Include <c>avares://Okisioli.Teacups.UI.Controls.Avalonia/Themes/RatingBar.axaml</c>
/// in the application merged resource dictionaries for the default theme. Replacement bar templates can use a
/// <see cref="Panel"/> named <c>PART_Stars</c>. The bar populates it with radio buttons,
/// each with a <see cref="RatingBarStar"/> as its content.
/// </remarks>
[PseudoClasses(":dragging")]
public sealed class RatingBar : TemplatedControl
{
    private const int MinimumMaxValue = 3;
    private const int DefaultMaxValue = 5;
    private const int MaximumMaxValue = 10;

    public static readonly StyledProperty<int> MaxValueProperty =
        AvaloniaProperty.Register<RatingBar, int>(
            nameof(MaxValue), defaultValue: DefaultMaxValue,
            coerce: static (_, value) => Math.Clamp(value, MinimumMaxValue, MaximumMaxValue));

    public static readonly StyledProperty<int> ValueProperty =
        AvaloniaProperty.Register<RatingBar, int>(
            nameof(Value), defaultBindingMode: BindingMode.TwoWay,
            coerce: static (owner, value) => Math.Clamp(value, 0, ((RatingBar)owner).MaxValue));

    public static readonly StyledProperty<bool> AllowClearProperty =
        AvaloniaProperty.Register<RatingBar, bool>(nameof(AllowClear));

    public static readonly StyledProperty<IBrush?> StarBrushProperty =
        AvaloniaProperty.Register<RatingBar, IBrush?>(nameof(StarBrush));

    public static readonly StyledProperty<bool> TintBorderProperty =
        AvaloniaProperty.Register<RatingBar, bool>(nameof(TintBorder));

    public static readonly StyledProperty<bool> FillPreviewedStarsProperty =
        AvaloniaProperty.Register<RatingBar, bool>(nameof(FillPreviewedStars), defaultValue: true);

    public static readonly StyledProperty<Geometry?> StarGeometryProperty =
        AvaloniaProperty.Register<RatingBar, Geometry?>(nameof(StarGeometry));

    public static readonly StyledProperty<IDataTemplate?> StarTemplateProperty =
        AvaloniaProperty.Register<RatingBar, IDataTemplate?>(nameof(StarTemplate));

    private readonly List<RadioButton> stars = [];
    private Panel? starsPanel;
    private IPointer? activePointer;
    private int pressedStar;
    private int? previewStar;

    /// <summary>
    /// Gets or sets the number of rating options. The default is five, with a range of three to ten.
    /// </summary>
    public int MaxValue
    {
        get => GetValue(MaxValueProperty);
        set => SetValue(MaxValueProperty, value);
    }

    /// <summary>
    /// Gets or sets the rating. Zero means unrated. Values are clamped to zero through <see cref="MaxValue"/>.
    /// </summary>
    public int Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    /// <summary>
    /// Gets or sets whether activating the selected option clears the rating to zero. The default is false.
    /// </summary>
    public bool AllowClear
    {
        get => GetValue(AllowClearProperty);
        set => SetValue(AllowClearProperty, value);
    }

    /// <summary>Gets or sets the brush for filled stars and highlighted outlines.</summary>
    public IBrush? StarBrush
    {
        get => GetValue(StarBrushProperty);
        set => SetValue(StarBrushProperty, value);
    }

    /// <summary>
    /// Gets or sets whether empty stars use <see cref="StarBrush"/> at half opacity for their outlines.
    /// The default is false and uses the theme's neutral outline.
    /// </summary>
    public bool TintBorder
    {
        get => GetValue(TintBorderProperty);
        set => SetValue(TintBorderProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the default template shows stars that would be added with a
    /// translucent fill and stars that would be removed with an outline. Defaults to true.
    /// When false, additions use an outline and removals use a translucent fill.
    /// </summary>
    public bool FillPreviewedStars
    {
        get => GetValue(FillPreviewedStarsProperty);
        set => SetValue(FillPreviewedStarsProperty, value);
    }

    /// <summary>Gets or sets the geometry used by the default star visual.</summary>
    public Geometry? StarGeometry
    {
        get => GetValue(StarGeometryProperty);
        set => SetValue(StarGeometryProperty, value);
    }

    /// <summary>
    /// Gets or sets the visual template inside each radio button. Its data is a <see cref="RatingBarStar"/>.
    /// </summary>
    public IDataTemplate? StarTemplate
    {
        get => GetValue(StarTemplateProperty);
        set => SetValue(StarTemplateProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        EndPointerSelection();

        foreach (var star in stars)
        {
            star.IsCheckedChanged -= OnStarCheckedChanged;
            starsPanel?.Children.Remove(star);
        }

        stars.Clear();
        starsPanel = e.NameScope.Find<Panel>("PART_Stars");
        UpdateStarCount();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        EndPointerSelection();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == MaxValueProperty)
        {
            if (Value > MaxValue)
            {
                SetCurrentValue(ValueProperty, MaxValue);
            }
            else
            {
                CoerceValue(ValueProperty);
            }

            UpdateStarCount();
        }
        else if (change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled)
        {
            EndPointerSelection();
        }
        else if (change.Property == ValueProperty || change.Property == StarGeometryProperty ||
                 change.Property == StarBrushProperty || change.Property == TintBorderProperty ||
                 change.Property == StarTemplateProperty || change.Property == FillPreviewedStarsProperty)
        {
            UpdateStars();
        }
    }

    private void OnStarCheckedChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { IsChecked: true } star && e.Source == star)
        {
            int number = stars.IndexOf(star) + 1;
            if (number != Value)
            {
                SetCurrentValue(ValueProperty, number);
            }
        }
    }

    private void UpdateStarCount()
    {
        if (starsPanel is null)
        {
            return;
        }

        if (previewStar > MaxValue)
        {
            previewStar = activePointer is null ? null : MaxValue;
        }

        while (stars.Count > MaxValue)
        {
            var star = stars[^1];
            star.IsCheckedChanged -= OnStarCheckedChanged;
            stars.RemoveAt(stars.Count - 1);
            starsPanel.Children.Remove(star);
        }

        while (stars.Count < MaxValue)
        {
            int number = stars.Count + 1;
            var star = new StarButton(this, number);
            AutomationProperties.SetName(star, number == 1 ? "1 star" : $"{number} stars");
            star.IsCheckedChanged += OnStarCheckedChanged;
            stars.Add(star);
            starsPanel.Children.Add(star);
        }

        UpdateStars();
    }

    private bool TryBeginPointerSelection(StarButton star, int number, PointerPressedEventArgs e)
    {
        if (!star.IsEffectivelyEnabled || (e.Pointer.Type != PointerType.Touch &&
            (e.Pointer.Type != PointerType.Mouse ||
             e.GetCurrentPoint(star).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)))
        {
            return false;
        }

        e.PreventGestureRecognition();
        e.Handled = true;
        if (activePointer is null)
        {
            activePointer = e.Pointer;
            pressedStar = number;
            star.Focus(NavigationMethod.Pointer);
            PseudoClasses.Set(":dragging", e.Pointer.Type == PointerType.Mouse);
            e.Pointer.Capture(this);
            SetPreviewStar(number);
        }

        return true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer != activePointer)
        {
            return;
        }

        e.PreventGestureRecognition();
        e.Handled = true;
        int number = GetDragPreview(e);
        if (number != pressedStar)
        {
            pressedStar = 0;
        }

        SetPreviewStar(number);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer != activePointer || (e.Pointer.Type == PointerType.Mouse &&
            e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonReleased))
        {
            return;
        }

        e.PreventGestureRecognition();
        e.Handled = true;
        int number = previewStar.GetValueOrDefault();
        if (number > 0)
        {
            stars[number - 1].Focus(NavigationMethod.Pointer);
        }

        int rating = AllowClear && number == Value && number == pressedStar ? 0 : number;
        EndPointerSelection(e.Pointer.Type == PointerType.Mouse ? GetStarAtPointer(e) : null);
        SetCurrentValue(ValueProperty, rating);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (e.Pointer == activePointer)
        {
            EndPointerSelection();
        }
    }

    private int GetDragPreview(PointerEventArgs e)
    {
        Point position = e.GetPosition(starsPanel);
        double left = double.PositiveInfinity;
        double right = double.NegativeInfinity;
        double nearestRowDistance = double.PositiveInfinity;
        double nearestStarDistance = double.PositiveInfinity;
        int nearestStar = 0;

        // Pick the nearest row first so horizontal movement still works above or below the stars.
        for (int index = 0; index < stars.Count; index++)
        {
            Rect bounds = stars[index].Bounds;
            left = Math.Min(left, bounds.X);
            right = Math.Max(right, bounds.Right);
            double rowDistance = Math.Max(0, Math.Max(bounds.Y - position.Y, position.Y - bounds.Bottom));
            double starDistance = Math.Max(0, Math.Max(bounds.X - position.X, position.X - bounds.Right));
            if (rowDistance < nearestRowDistance || (rowDistance == nearestRowDistance && starDistance < nearestStarDistance))
            {
                nearestRowDistance = rowDistance;
                nearestStarDistance = starDistance;
                nearestStar = index + 1;
            }
        }

        if (position.X < left)
        {
            return 0;
        }

        return position.X >= right ? MaxValue : nearestStar;
    }

    private int? GetStarAtPointer(PointerEventArgs e)
    {
        for (int index = 0; index < stars.Count; index++)
        {
            var star = stars[index];
            if (star.IsEffectivelyEnabled && star.IsEffectivelyVisible &&
                new Rect(star.Bounds.Size).Contains(e.GetPosition(star)))
            {
                return index + 1;
            }
        }

        return null;
    }

    private void EndPointerSelection(int? nextPreviewStar = null)
    {
        var pointer = activePointer;
        activePointer = null;
        pressedStar = 0;
        PseudoClasses.Set(":dragging", false);
        if (pointer?.Captured == this)
        {
            pointer.Capture(null);
        }

        SetPreviewStar(nextPreviewStar);
    }

    private void SetPreviewStar(int? number)
    {
        if (previewStar != number)
        {
            previewStar = number;
            UpdateStars();
        }
    }

    private void UpdateStars()
    {
        int value = Value;
        bool fillPreviewedStars = FillPreviewedStars;
        for (int index = 0; index < stars.Count; index++)
        {
            var star = stars[index];
            int number = index + 1;
            bool filled = number <= value;
            star.SetCurrentValue(ToggleButton.IsCheckedProperty, number == value);
            star.SetCurrentValue(ContentControl.ContentTemplateProperty, StarTemplate);
            bool previewed = !filled && number <= previewStar;
            bool dimmed = filled && number > previewStar;
            star.SetCurrentValue(ContentControl.ContentProperty, new RatingBarStar(
                number, filled, StarGeometry, StarBrush, previewed, dimmed,
                TintBorder && !filled && !previewed) { FillPreviewedStars = fillPreviewedStars });
        }
    }

    private sealed class StarButton(RatingBar owner, int number) : RadioButton
    {
        protected override Type StyleKeyOverride => typeof(RadioButton);

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            if (!owner.TryBeginPointerSelection(this, number, e))
            {
                base.OnPointerPressed(e);
            }
        }

        protected override void OnPointerEntered(PointerEventArgs e)
        {
            base.OnPointerEntered(e);
            if (IsEffectivelyEnabled && owner.activePointer is null && e.Pointer.Type == PointerType.Mouse)
            {
                owner.SetPreviewStar(number);
            }
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            if (owner.activePointer is null && owner.previewStar == number && e.Pointer.Type == PointerType.Mouse)
            {
                owner.SetPreviewStar(null);
            }
        }

        protected override void Toggle()
        {
            if (IsChecked == true && owner.AllowClear)
            {
                owner.SetCurrentValue(ValueProperty, 0);
                return;
            }

            base.Toggle();
        }
    }
}
