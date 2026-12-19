using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.VisualTree;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Xunit;
using AvaloniaPath = Avalonia.Controls.Shapes.Path;

namespace Okisioli.Teacups.UI.Core.Avalonia.Tests;

[Collection(nameof(AvaloniaUiTests))]
public sealed class RatingBarTests(AvaloniaUiThread uiThread)
{
    [Fact]
    public Task Value_WhenBound_UpdatesSelectionAndClearsInBothDirections() => uiThread.RunAsync(() =>
    {
        var source = new Border { Tag = 3 };
        var rating = new RatingBar();
        using var binding = rating.Bind(RatingBar.ValueProperty, new Binding(nameof(Control.Tag)) { Source = source });

        WithRatings(_ =>
        {
            var stars = GetStars(rating);
            Assert.Equal(3, rating.Value);
            AssertSelection(stars, 3);

            stars[4].IsChecked = true;
            Assert.Equal(5, rating.Value);
            Assert.Equal(5, source.Tag);
            AssertSelection(stars, 5);

            source.Tag = 0;
            Assert.Equal(0, rating.Value);
            AssertSelection(stars, 0);
        }, rating);

        return Task.CompletedTask;
    });

    [Fact]
    public Task Selection_WithTwoRatingBars_StaysInItsOwnGroup() => uiThread.RunAsync(() =>
    {
        var first = new RatingBar { Value = 1 };
        var second = new RatingBar { Value = 4 };

        WithRatings(_ =>
        {
            var firstStars = GetStars(first);
            var secondStars = GetStars(second);
            firstStars[1].IsChecked = true;

            Assert.Equal(2, first.Value);
            Assert.Equal(4, second.Value);
            AssertSelection(firstStars, 2);
            AssertSelection(secondStars, 4);
        }, first, second);

        return Task.CompletedTask;
    });

    [Fact]
    public Task StarTemplate_WhenReplaced_PreservesTheRadioButtonsAndTheirState() => uiThread.RunAsync(() =>
    {
        var shape = Geometry.Parse("M 0,0 L 10,0 5,10 Z");
        var rating = new RatingBar
        {
            Value = 1,
            StarGeometry = shape,
            FilledFill = Brushes.Purple,
            FilledStroke = Brushes.Black,
            EmptyFill = Brushes.Transparent,
            EmptyStroke = Brushes.Gray,
            StrokeThickness = 2,
        };

        WithRatings(window =>
        {
            var stars = GetStars(rating);
            var filled = Assert.Single(stars[0].GetVisualDescendants().OfType<AvaloniaPath>());
            Assert.Same(shape, filled.Data);
            Assert.Same(Brushes.Purple, filled.Fill);
            Assert.Same(Brushes.Black, filled.Stroke);
            Assert.Equal(2, filled.StrokeThickness);
            var empty = Assert.Single(stars[1].GetVisualDescendants().OfType<AvaloniaPath>());
            Assert.Same(Brushes.Transparent, empty.Fill);
            Assert.Same(Brushes.Gray, empty.Stroke);
            Assert.Equal(2, empty.StrokeThickness);

            rating.StarTemplate = new FuncDataTemplate<RatingBarStar>((star, _) =>
                new TextBlock { Text = star?.IsFilled == true ? "Rated" : "Unrated" });
            window.UpdateLayout();

            Assert.Same(stars[0], GetStars(rating)[0]);
            Assert.Equal("1 star", AutomationProperties.GetName(stars[0]));
            Assert.Equal("Rated", Assert.Single(stars[0].GetVisualDescendants().OfType<TextBlock>()).Text);
            AssertSelection(stars, 1);

            stars[1].IsChecked = true;
            window.UpdateLayout();

            Assert.Equal(2, rating.Value);
            Assert.Equal("Rated", Assert.Single(stars[1].GetVisualDescendants().OfType<TextBlock>()).Text);
        }, rating);

        return Task.CompletedTask;
    });

    private static RadioButton[] GetStars(RatingBar rating) =>
        rating.GetVisualDescendants().OfType<RadioButton>().ToArray();

    private static void AssertSelection(RadioButton[] stars, int value)
    {
        Assert.Equal(5, stars.Length);
        for (int index = 0; index < stars.Length; index++)
        {
            int number = index + 1;
            Assert.Equal(number == value, stars[index].IsChecked);
            Assert.Equal(number <= value, Assert.IsType<RatingBarStar>(stars[index].Content).IsFilled);
        }
    }

    private static void WithRatings(Action<Window> test, params RatingBar[] ratings)
    {
        var panel = new StackPanel();
        foreach (var rating in ratings)
        {
            panel.Children.Add(rating);
        }

        var window = new Window
        {
            Width = 320,
            Height = 160,
            ShowInTaskbar = false,
            ShowActivated = false,
            Opacity = 0,
        };
        var theme = new Uri("avares://Okisioli.Teacups.UI.Controls.Avalonia/Themes/RatingBar.axaml");
        window.Resources.MergedDictionaries.Add(new ResourceInclude(theme) { Source = theme });
        window.Content = panel;

        try
        {
            window.Show();
            window.UpdateLayout();
            test(window);
        }
        finally
        {
            window.Close();
        }
    }
}