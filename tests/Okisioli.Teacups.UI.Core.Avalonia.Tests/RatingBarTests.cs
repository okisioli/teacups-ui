using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Threading;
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
            StarBrush = Brushes.Purple,
        };

        WithRatings(window =>
        {
            var stars = GetStars(rating);
            var filled = GetStarVisual(stars[0]);
            Assert.Same(shape, filled.Data);
            Assert.Same(Brushes.Purple, filled.Fill);
            Assert.Same(Brushes.Purple, filled.Stroke);
            var empty = GetStarVisual(stars[1]);
            Assert.Null(empty.Fill);
            Assert.NotNull(empty.Stroke);
            Assert.NotSame(Brushes.Purple, empty.Stroke);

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

    [Fact]
    public Task MaxValue_WhenChanged_UpdatesOptionsAndClampsTheBoundRating() => uiThread.RunAsync(() =>
    {
        var rating = new RatingBar { MaxValue = 15 };
        var source = new Border { Tag = 8 };
        using var binding = rating.Bind(RatingBar.ValueProperty, new Binding(nameof(Control.Tag)) { Source = source });

        WithRatings(window =>
        {
            Assert.Equal(10, rating.MaxValue);
            AssertSelection(GetStars(rating), 8, 10);

            rating.MaxValue = 1;
            window.UpdateLayout();

            Assert.Equal(3, rating.MaxValue);
            Assert.Equal(3, source.Tag);
            AssertSelection(GetStars(rating), 3, 3);

            rating.MaxValue = 7;
            window.UpdateLayout();

            AssertSelection(GetStars(rating), 3, 7);
            GetStars(rating)[6].IsChecked = true;
            Assert.Equal(7, source.Tag);
        }, rating);

        return Task.CompletedTask;
    });

    [Fact]
    public Task AllowClear_WhenActivatingTheSelectedOption_ClearsOnlyWhenEnabled() => uiThread.RunAsync(() =>
    {
        var rating = new RatingBar();
        var source = new Border { Tag = 2 };
        using var binding = rating.Bind(RatingBar.ValueProperty, new Binding(nameof(Control.Tag)) { Source = source });

        WithRatings(_ =>
        {
            var stars = GetStars(rating);
            Assert.False(rating.AllowClear);
            Activate(stars[1]);
            AssertSelection(stars, 2);

            rating.AllowClear = true;
            Activate(stars[2]);
            AssertSelection(stars, 3);
            Assert.Equal(3, source.Tag);

            Activate(stars[2]);
            AssertSelection(stars, 0);
            Assert.Equal(0, source.Tag);
        }, rating);

        return Task.CompletedTask;
    });

    [Fact]
    public Task Hover_OverEmptyOptions_PreviewsAdditionsWithoutChangingTheRating() => uiThread.RunAsync(() =>
    {
        var rating = new RatingBar { Value = 1, StarBrush = Brushes.Purple, TintBorder = true };

        WithRatings(window =>
        {
            var stars = GetStars(rating);
            var pointer = new Pointer(1, PointerType.Mouse, true);
            AssertOutline(stars[1], Brushes.Purple, 0.5);

            SetPointerOver(stars[2], window, pointer, true);
            window.UpdateLayout();

            AssertSelection(stars, 1);
            Assert.Same(Brushes.Purple, GetStarVisual(stars[1]).Fill);
            Assert.Equal(0.5, GetStarVisual(stars[1]).Opacity);
            Assert.Same(Brushes.Purple, GetStarVisual(stars[2]).Fill);
            Assert.Equal(0.5, GetStarVisual(stars[2]).Opacity);
            AssertOutline(stars[3], Brushes.Purple, 0.5);

            rating.FillPreviewedStars = false;
            window.UpdateLayout();

            AssertSelection(stars, 1);
            AssertOutline(stars[1], Brushes.Purple, 1);
            AssertOutline(stars[2], Brushes.Purple, 1);
            AssertOutline(stars[3], Brushes.Purple, 0.5);

            SetPointerOver(stars[2], window, pointer, false);
            window.UpdateLayout();

            AssertOutline(stars[1], Brushes.Purple, 0.5);
            AssertOutline(stars[2], Brushes.Purple, 0.5);
        }, rating);

        return Task.CompletedTask;
    });

    [Fact]
    public Task Hover_OverFilledOptions_PreviewsRemovalsWithoutChangingTheRating() => uiThread.RunAsync(() =>
    {
        var rating = new RatingBar { Value = 4, StarBrush = Brushes.Purple };

        WithRatings(window =>
        {
            var stars = GetStars(rating);
            var pointer = new Pointer(1, PointerType.Mouse, true);
            SetPointerOver(stars[1], window, pointer, true);
            window.UpdateLayout();

            AssertSelection(stars, 4);
            Assert.Equal(1, GetStarVisual(stars[0]).Opacity);
            Assert.Equal(1, GetStarVisual(stars[1]).Opacity);
            AssertOutline(stars[2], Brushes.Purple, 1);
            AssertOutline(stars[3], Brushes.Purple, 1);

            rating.FillPreviewedStars = false;
            window.UpdateLayout();

            AssertSelection(stars, 4);
            Assert.Equal(0.5, GetStarVisual(stars[2]).Opacity);
            Assert.Equal(0.5, GetStarVisual(stars[3]).Opacity);
            Assert.Same(Brushes.Purple, GetStarVisual(stars[2]).Fill);
            Assert.Same(Brushes.Purple, GetStarVisual(stars[3]).Fill);

            SetPointerOver(stars[1], window, pointer, false);
            window.UpdateLayout();

            Assert.Equal(1, GetStarVisual(stars[2]).Opacity);
            Assert.Equal(1, GetStarVisual(stars[3]).Opacity);
        }, rating);

        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(PointerType.Mouse)]
    [InlineData(PointerType.Touch)]
    public Task PointerDrag_AcrossOptions_PreviewsUntilRelease(PointerType pointerType) => uiThread.RunAsync(() =>
    {
        var source = new Border { Tag = 3 };
        var rating = new RatingBar();
        using var binding = rating.Bind(RatingBar.ValueProperty, new Binding(nameof(Control.Tag)) { Source = source });
        WithRatings(window =>
        {
            var stars = GetStars(rating);
            var pointer = new Pointer(1, pointerType, true);
            AssertSelection(stars, 3);

            PressStar(stars[3], window, pointer);
            Assert.Same(rating, pointer.Captured);
            Assert.True(Assert.IsType<RatingBarStar>(stars[3].Content).IsPreviewed);
            Assert.Equal(3, source.Tag);

            Point destination = GetStarCenter(stars[1], window);
            MovePointer(rating, window, pointer, destination);
            Assert.True(Assert.IsType<RatingBarStar>(stars[2].Content).IsDimmed);
            Assert.False(Assert.IsType<RatingBarStar>(stars[3].Content).IsPreviewed);
            Assert.Equal(3, source.Tag);
            AssertSelection(stars, 3);

            ReleasePointer(rating, window, pointer, destination);
            Assert.Null(pointer.Captured);
            Assert.Equal(2, source.Tag);
            AssertSelection(stars, 2);
        }, rating);

        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(PointerType.Mouse, 0)]
    [InlineData(PointerType.Mouse, 4)]
    [InlineData(PointerType.Mouse, 5)]
    [InlineData(PointerType.Touch, 0)]
    [InlineData(PointerType.Touch, 4)]
    [InlineData(PointerType.Touch, 5)]
    public Task PointerDrag_OutsideRatingBar_CommitsPreviewOnRelease(PointerType pointerType, int expected) => uiThread.RunAsync(() =>
    {
        var rating = new RatingBar { Value = 2 };
        WithRatings(window =>
        {
            var stars = GetStars(rating);
            var pointer = new Pointer(1, pointerType, true);
            var originalCursor = rating.Cursor;
            PressStar(stars[2], window, pointer);

            Point destination = expected switch
            {
                0 => GetStarCenter(stars[0], window) + new Vector(-60, -60),
                5 => GetStarCenter(stars[4], window) + new Vector(60, -60),
                _ => GetStarCenter(stars[3], window) + new Vector(0, 60),
            };
            MovePointer(rating, window, pointer, destination);
            AssertSelection(stars, 2);
            if (pointerType == PointerType.Mouse)
            {
                Assert.Equal("Hand", rating.Cursor?.ToString());
            }

            for (int index = 0; index < stars.Length; index++)
            {
                int number = index + 1;
                var star = Assert.IsType<RatingBarStar>(stars[index].Content);
                Assert.Equal(number > 2 && number <= expected, star.IsPreviewed);
                Assert.Equal(number <= 2 && number > expected, star.IsDimmed);
            }

            ReleasePointer(rating, window, pointer, destination);
            AssertSelection(stars, expected);
            Assert.Null(pointer.Captured);
            Assert.Same(originalCursor, rating.Cursor);
        }, rating);

        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(PointerType.Mouse)]
    [InlineData(PointerType.Touch)]
    public Task PointerSelection_WhenReleasedOnSelectedStar_ClearsOnlyWhenEnabled(PointerType pointerType) => uiThread.RunAsync(() =>
    {
        var rating = new RatingBar { Value = 3 };
        WithRatings(window =>
        {
            var star = GetStars(rating)[2];
            var pointer = new Pointer(1, pointerType, true);
            Point center = GetStarCenter(star, window);

            PressStar(star, window, pointer);
            ReleasePointer(rating, window, pointer, center);
            Assert.Equal(3, rating.Value);

            rating.AllowClear = true;
            PressStar(star, window, pointer);
            Assert.Equal(3, rating.Value);
            ReleasePointer(rating, window, pointer, center);
            Assert.Equal(0, rating.Value);
        }, rating);

        return Task.CompletedTask;
    });

    [Fact]
    public Task PointerSelection_WhenCaptureIsLost_ClearsPreviewWithoutCommitting() => uiThread.RunAsync(() =>
    {
        var rating = new RatingBar { Value = 2 };
        WithRatings(window =>
        {
            var star = GetStars(rating)[3];
            var pointer = new Pointer(1, PointerType.Touch, true);
            PressStar(star, window, pointer);
            Assert.True(Assert.IsType<RatingBarStar>(star.Content).IsPreviewed);

            pointer.Capture(null);
            Assert.False(Assert.IsType<RatingBarStar>(star.Content).IsPreviewed);
            ReleasePointer(rating, window, pointer, GetStarCenter(star, window));
            Assert.Equal(2, rating.Value);
        }, rating);

        return Task.CompletedTask;
    });

    [Fact]
    public Task HitTest_OnEitherSideOfStarBoundary_HitsTheCorrespondingButton() => uiThread.RunAsync(async () =>
    {
        var rating = new RatingBar { Value = 2 };
        var window = CreateRatingWindow(rating);
        window.Opacity = 0.01;
        try
        {
            window.Show();
            window.UpdateLayout();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            var compositionVisual = ElementComposition.GetElementVisual(window);
            Assert.NotNull(compositionVisual);
            await compositionVisual.Compositor.RequestCommitAsync();

            var stars = GetStars(rating);
            var third = stars[2];
            var fourth = stars[3];
            AssertHitsStar(third, third.Bounds.Width - 0.5);
            AssertHitsStar(fourth, 0.5);

            void AssertHitsStar(RadioButton star, double x)
            {
                var point = star.TranslatePoint(new Point(x, star.Bounds.Height / 2), window);
                Assert.NotNull(point);
                var hit = window.InputHitTest(point.Value) as Visual;
                Assert.Same(star, hit?.FindAncestorOfType<RadioButton>(includeSelf: true));
            }
        }
        finally
        {
            window.Close();
        }
    });

    private static Point GetStarCenter(RadioButton star, Window window) =>
        star.TranslatePoint(new Rect(star.Bounds.Size).Center, window)!.Value;

    private static void PressStar(RadioButton star, Window window, Pointer pointer)
    {
        var press = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        star.RaiseEvent(new PointerPressedEventArgs(star, pointer, window, GetStarCenter(star, window), 0,
            press, KeyModifiers.None));
    }

    private static void MovePointer(RatingBar rating, Window window, Pointer pointer, Point position)
    {
        var move = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
        rating.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, rating, pointer, window, position,
            1, move, KeyModifiers.None));
    }

    private static void ReleasePointer(RatingBar rating, Window window, Pointer pointer, Point position)
    {
        var release = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
        rating.RaiseEvent(new PointerReleasedEventArgs(rating, pointer, window, position, 2,
            release, KeyModifiers.None, MouseButton.Left));
    }

    private static void SetPointerOver(RadioButton star, Window window, Pointer pointer, bool entered)
    {
        var pointerEvent = entered ? InputElement.PointerEnteredEvent : InputElement.PointerExitedEvent;
        var properties = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other);
        star.RaiseEvent(new PointerEventArgs(pointerEvent, star, pointer, window, default, 0,
            properties, KeyModifiers.None));
    }

    private static void AssertOutline(RadioButton star, IBrush brush, double opacity)
    {
        var visual = GetStarVisual(star);
        Assert.Null(visual.Fill);
        Assert.Same(brush, visual.Stroke);
        Assert.Equal(opacity, visual.Opacity);
    }

    private static AvaloniaPath GetStarVisual(RadioButton star) =>
        Assert.Single(star.GetVisualDescendants().OfType<AvaloniaPath>());

    private static void Activate(RadioButton radioButton) =>
        radioButton.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });

    private static RadioButton[] GetStars(RatingBar rating) =>
        rating.GetVisualDescendants().OfType<RadioButton>().ToArray();

    private static void AssertSelection(RadioButton[] stars, int value, int maxValue = 5)
    {
        Assert.Equal(maxValue, stars.Length);
        for (int index = 0; index < stars.Length; index++)
        {
            int number = index + 1;
            Assert.Equal(number == value, stars[index].IsChecked);
            Assert.Equal(number <= value, Assert.IsType<RatingBarStar>(stars[index].Content).IsFilled);
        }
    }

    private static void WithRatings(Action<Window> test, params RatingBar[] ratings)
    {
        var window = CreateRatingWindow(ratings);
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

    private static Window CreateRatingWindow(params RatingBar[] ratings)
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
        return window;
    }
}
