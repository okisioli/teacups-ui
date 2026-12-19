using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Media;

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

    public static readonly StyledProperty<IBrush?> FilledFillProperty =
        AvaloniaProperty.Register<RatingBar, IBrush?>(nameof(FilledFill));

    public static readonly StyledProperty<IBrush?> FilledStrokeProperty =
        AvaloniaProperty.Register<RatingBar, IBrush?>(nameof(FilledStroke));

    public static readonly StyledProperty<IBrush?> EmptyFillProperty =
        AvaloniaProperty.Register<RatingBar, IBrush?>(nameof(EmptyFill));

    public static readonly StyledProperty<IBrush?> EmptyStrokeProperty =
        AvaloniaProperty.Register<RatingBar, IBrush?>(nameof(EmptyStroke));

    public static readonly StyledProperty<double> StrokeThicknessProperty =
        AvaloniaProperty.Register<RatingBar, double>(
            nameof(StrokeThickness), defaultValue: 1.5,
            validate: static value => double.IsFinite(value) && value >= 0);

    public static readonly StyledProperty<Geometry?> StarGeometryProperty =
        AvaloniaProperty.Register<RatingBar, Geometry?>(nameof(StarGeometry));

    public static readonly StyledProperty<IDataTemplate?> StarTemplateProperty =
        AvaloniaProperty.Register<RatingBar, IDataTemplate?>(nameof(StarTemplate));

    private readonly List<RadioButton> stars = [];
    private Panel? starsPanel;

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

    /// <summary>Gets or sets the interior brush for rated stars.</summary>
    public IBrush? FilledFill
    {
        get => GetValue(FilledFillProperty);
        set => SetValue(FilledFillProperty, value);
    }

    /// <summary>Gets or sets the outline brush for rated stars.</summary>
    public IBrush? FilledStroke
    {
        get => GetValue(FilledStrokeProperty);
        set => SetValue(FilledStrokeProperty, value);
    }

    /// <summary>Gets or sets the interior brush for unrated stars.</summary>
    public IBrush? EmptyFill
    {
        get => GetValue(EmptyFillProperty);
        set => SetValue(EmptyFillProperty, value);
    }

    /// <summary>Gets or sets the outline brush for unrated stars.</summary>
    public IBrush? EmptyStroke
    {
        get => GetValue(EmptyStrokeProperty);
        set => SetValue(EmptyStrokeProperty, value);
    }

    /// <summary>Gets or sets the outline width in device-independent pixels for every star.</summary>
    public double StrokeThickness
    {
        get => GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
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

        foreach (var star in stars)
        {
            star.IsCheckedChanged -= OnStarCheckedChanged;
            starsPanel?.Children.Remove(star);
        }

        stars.Clear();
        starsPanel = e.NameScope.Find<Panel>("PART_Stars");
        UpdateStarCount();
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
        else if (change.Property == ValueProperty || change.Property == StarGeometryProperty ||
                 change.Property == FilledFillProperty || change.Property == FilledStrokeProperty ||
                 change.Property == EmptyFillProperty || change.Property == EmptyStrokeProperty ||
                 change.Property == StrokeThicknessProperty || change.Property == StarTemplateProperty)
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
            var star = new StarButton(this);
            AutomationProperties.SetName(star, number == 1 ? "1 star" : $"{number} stars");
            star.IsCheckedChanged += OnStarCheckedChanged;
            stars.Add(star);
            starsPanel.Children.Add(star);
        }

        UpdateStars();
    }

    private void UpdateStars()
    {
        int value = Value;
        for (int index = 0; index < stars.Count; index++)
        {
            var star = stars[index];
            int number = index + 1;
            bool filled = number <= value;
            star.SetCurrentValue(ToggleButton.IsCheckedProperty, number == value);
            star.SetCurrentValue(ContentControl.ContentTemplateProperty, StarTemplate);
            star.SetCurrentValue(ContentControl.ContentProperty, new RatingBarStar(
                number, filled, StarGeometry, filled ? FilledFill : EmptyFill,
                filled ? FilledStroke : EmptyStroke, StrokeThickness));
        }
    }

    private sealed class StarButton(RatingBar owner) : RadioButton
    {
        protected override Type StyleKeyOverride => typeof(RadioButton);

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
