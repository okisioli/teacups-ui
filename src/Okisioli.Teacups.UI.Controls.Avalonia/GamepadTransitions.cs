using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;

namespace Okisioli.Teacups.UI.Controls.Avalonia;

internal static class GamepadTransitions
{
    internal static readonly TimeSpan SelectionSnapDuration = TimeSpan.FromMilliseconds(180);
    internal static readonly TimeSpan ThumbColorDuration = TimeSpan.FromMilliseconds(150);
    internal static readonly TimeSpan TrackColorDuration = TimeSpan.FromMilliseconds(240);

    internal static DoubleTransition ThumbSnapTransition() => Transition(TranslateTransform.XProperty, SelectionSnapDuration);

    internal static Transitions PositionTransitions(TimeSpan duration) =>
    [
        Transition(TranslateTransform.XProperty, duration),
        Transition(TranslateTransform.YProperty, duration)
    ];

    internal static BrushTransition ThumbColorTransition() => new()
    {
        Property = Button.BackgroundProperty,
        Duration = ThumbColorDuration
    };

    internal static BrushTransition TrackColorTransition(AvaloniaProperty property) => new()
    {
        Property = property,
        Duration = TrackColorDuration,
        Easing = new SineEaseInOut()
    };

    internal static DoubleTransition Transition(AvaloniaProperty property, TimeSpan duration) => new()
    {
        Property = property,
        Duration = duration,
        Easing = new CubicEaseOut()
    };
}
