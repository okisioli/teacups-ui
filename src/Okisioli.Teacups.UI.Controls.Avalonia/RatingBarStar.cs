using Avalonia.Media;

namespace Okisioli.Teacups.UI.Controls.Avalonia;

/// <summary>Provides the values available to a <see cref="RatingBar.StarTemplate"/>.</summary>
/// <param name="Number">The rating selected by this option, from one through the bar maximum.</param>
/// <param name="IsFilled">Whether this option falls within the selected rating.</param>
/// <param name="Geometry">The geometry specified by the bar.</param>
/// <param name="Fill">The interior brush for the current filled or empty state.</param>
/// <param name="Stroke">The outline brush for the current filled or empty state.</param>
/// <param name="StrokeThickness">The shared outline width in device-independent pixels.</param>
public sealed record RatingBarStar(
    int Number,
    bool IsFilled,
    Geometry? Geometry,
    IBrush? Fill,
    IBrush? Stroke,
    double StrokeThickness);