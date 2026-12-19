using Avalonia;
using Avalonia.Controls;

namespace Okisioli.Teacups.UI.Core.Avalonia;

internal sealed class DialogActionPanel : WrapPanel
{
    internal bool UseSplitLayout { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (!UseSplitLayout)
            return base.MeasureOverride(availableSize);

        foreach (var button in Children.Where(button => button.IsVisible))
            button.Measure(availableSize);

        var desired = LayoutActions(availableSize.Width, arrange: false);
        return new Size(double.IsFinite(availableSize.Width) ? availableSize.Width : desired.Width, desired.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (!UseSplitLayout)
            return base.ArrangeOverride(finalSize);

        LayoutActions(finalSize.Width, arrange: true);
        return finalSize;
    }

    private Size LayoutActions(double width, bool arrange)
    {
        var neutral = Children.FirstOrDefault();
        var endActions = Children.Skip(1).Where(button => button.IsVisible).ToArray();
        var neutralSize = neutral is { IsVisible: true } ? neutral.DesiredSize : default;
        var endWidth = endActions.Sum(button => button.DesiredSize.Width);
        var endHeight = endActions.Select(button => button.DesiredSize.Height).DefaultIfEmpty().Max();
        var totalWidth = neutralSize.Width + endWidth;

        if (arrange && neutral is { IsVisible: true })
            neutral.Arrange(new Rect(default, neutralSize));

        if (endWidth > width)
        {
            var top = neutralSize.Height;
            foreach (var button in endActions)
            {
                if (arrange)
                    button.Arrange(new Rect(new Point(width - button.DesiredSize.Width, top), button.DesiredSize));

                top += button.DesiredSize.Height;
            }

            return new Size(width, top);
        }

        // Keep the end actions together on a second row when they cannot fit beside Neutral.
        var endTop = totalWidth > width ? neutralSize.Height : 0;
        var left = width - endWidth;
        foreach (var button in endActions)
        {
            if (arrange)
                button.Arrange(new Rect(new Point(left, endTop), button.DesiredSize));

            left += button.DesiredSize.Width;
        }

        return new Size(Math.Min(width, totalWidth), Math.Max(neutralSize.Height, endTop + endHeight));
    }
}
