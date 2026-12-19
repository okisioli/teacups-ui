using Avalonia.Media;

namespace Okisioli.Teacups.UI.Controls.Avalonia;

/// <summary>Provides the values available to a <see cref="RatingBar.StarTemplate"/>.</summary>
/// <param name="Number">The rating selected by this option, from one through the bar maximum.</param>
/// <param name="IsFilled">Whether this option falls within the selected rating.</param>
/// <param name="Geometry">The geometry specified by the bar.</param>
/// <param name="StarBrush">The brush for filled stars and highlighted outlines.</param>
/// <param name="IsPreviewed">Whether hovering previews adding this empty star.</param>
/// <param name="IsDimmed">Whether hovering previews removing this filled star.</param>
/// <param name="IsBorderTinted">Whether this empty star uses a translucent outline in the star brush.</param>
public sealed record RatingBarStar(
    int Number,
    bool IsFilled,
    Geometry? Geometry,
    IBrush? StarBrush,
    bool IsPreviewed,
    bool IsDimmed,
    bool IsBorderTinted)
{
    /// <inheritdoc cref="RatingBar.FillPreviewedStars" />
    public bool FillPreviewedStars { get; init; } = true;
}
