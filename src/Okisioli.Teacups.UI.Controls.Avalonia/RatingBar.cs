using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Okisioli.Teacups.UI.Controls.Avalonia;

/// <summary>
/// Lets the user select a rating from one to five stars.
/// </summary>
/// <remarks>
/// Include <c>avares://Okisioli.Teacups.UI.Controls.Avalonia/Themes/RatingBar.axaml</c>
/// in the application merged resource dictionaries for the default theme. Replacement bar templates can use
/// sibling <see cref="RadioButton"/> parts named <c>PART_Star1</c> through <c>PART_Star5</c>.
/// The bar sets each part's checked state and supplies a <see cref="RatingBarStar"/> as its content.
/// </remarks>
public sealed class RatingBar : TemplatedControl
{
    private const int StarCount = 5;

    public static readonly StyledProperty<int> ValueProperty =
        AvaloniaProperty.Register<RatingBar, int>(
            nameof(Value), defaultBindingMode: BindingMode.TwoWay,
            coerce: static (_, value) => Math.Clamp(value, 0, StarCount));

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

    private readonly RadioButton?[] stars = new RadioButton?[StarCount];

    /// <summary>
    /// Gets or sets the rating. Zero means unrated. Values are clamped to the range 0 to 5.
    /// </summary>
    public int Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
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

        for (int index = 0; index < stars.Length; index++)
        {
            if (stars[index] is { } previous)
            {
                previous.IsCheckedChanged -= OnStarCheckedChanged;
            }

            var star = e.NameScope.Find<RadioButton>($"PART_Star{index + 1}");
            stars[index] = star;
            if (star is not null)
            {
                star.IsCheckedChanged += OnStarCheckedChanged;
            }
        }

        UpdateStars();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == ValueProperty || change.Property == StarGeometryProperty ||
            change.Property == FilledFillProperty || change.Property == FilledStrokeProperty ||
            change.Property == EmptyFillProperty || change.Property == EmptyStrokeProperty ||
            change.Property == StrokeThicknessProperty)
        {
            UpdateStars();
        }
    }

    private void OnStarCheckedChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { IsChecked: true } star && e.Source == star)
        {
            int number = Array.IndexOf(stars, star) + 1;
            if (number != Value)
            {
                SetCurrentValue(ValueProperty, number);
            }
        }
    }

    private void UpdateStars()
    {
        int value = Value;
        for (int index = 0; index < stars.Length; index++)
        {
            if (stars[index] is not { } star)
            {
                continue;
            }

            int number = index + 1;
            bool filled = number <= value;
            star.SetCurrentValue(ToggleButton.IsCheckedProperty, number == value);
            star.SetCurrentValue(ContentControl.ContentProperty, new RatingBarStar(
                number, filled, StarGeometry, filled ? FilledFill : EmptyFill,
                filled ? FilledStroke : EmptyStroke, StrokeThickness));
        }
    }
}