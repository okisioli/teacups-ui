using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Xunit;

namespace Okisioli.Teacups.UI.Core.Avalonia.Tests;

[Collection(nameof(AvaloniaUiTests))]
public sealed class FluentStylesTests(AvaloniaUiThread uiThread)
{
    [Fact]
    public Task Overlay_AppliesSharedStylesAndRespectsThemeAndLocalOverrides() => uiThread.RunAsync(() =>
    {
        var application = Application.Current!;
        var resourcesUri = new Uri("avares://Okisioli.Teacups.UI.Themes.Avalonia/Themes/FluentResources.axaml");
        var stylesUri = new Uri("avares://Okisioli.Teacups.UI.Themes.Avalonia/Themes/FluentStyles.axaml");
        var resources = new ResourceInclude(resourcesUri) { Source = resourcesUri };
        var styles = new StyleInclude(stylesUri) { Source = stylesUri };
        var button = new Button { Content = "Button" };
        var textBox = new TextBox();
        var heading = new TextBlock { Text = "Heading", Classes = { "heading" } };
        var muted = new TextBlock { Text = "Muted", Classes = { "muted" } };
        var panel = new Border
        {
            Classes = { "panel" },
            Child = new StackPanel { Children = { button, textBox, heading, muted } }
        };
        var window = new Window
        {
            Content = panel,
            Width = 320,
            Height = 240,
            ShowActivated = false,
            ShowInTaskbar = false,
            Opacity = 0,
            RequestedThemeVariant = ThemeVariant.Dark,
        };

        application.Resources.MergedDictionaries.Add(resources);
        application.Styles.Add(styles);
        try
        {
            window.Show();
            window.UpdateLayout();

            Assert.Equal(new CornerRadius(20), button.CornerRadius);
            Assert.Equal(new Thickness(14, 8), button.Padding);
            Assert.Equal(new CornerRadius(8), textBox.CornerRadius);
            Assert.Equal(new Thickness(12, 9), textBox.Padding);
            Assert.Equal(new CornerRadius(16), panel.CornerRadius);
            Assert.Equal(new Thickness(20), panel.Padding);
            Assert.Equal(18, heading.FontSize);
            Assert.Equal(FontWeight.SemiBold, heading.FontWeight);
            Assert.Equal(Color.Parse("#242424"), Assert.IsAssignableFrom<ISolidColorBrush>(panel.Background).Color);
            Assert.Equal(Color.Parse("#C0C0C0"), Assert.IsAssignableFrom<ISolidColorBrush>(muted.Foreground).Color);

            window.RequestedThemeVariant = ThemeVariant.Light;
            window.UpdateLayout();
            Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(panel.Background).Color);
            Assert.Equal(Color.Parse("#595959"), Assert.IsAssignableFrom<ISolidColorBrush>(muted.Foreground).Color);

            window.Resources["TeacupsPanelBrush"] = Brushes.Purple;
            window.Resources["TeacupsButtonCornerRadius"] = new CornerRadius(10);
            panel.Padding = new Thickness(28);
            window.UpdateLayout();
            Assert.Equal(Colors.Purple, Assert.IsAssignableFrom<ISolidColorBrush>(panel.Background).Color);
            Assert.Equal(new Thickness(28), panel.Padding);
            Assert.Equal(new CornerRadius(10), button.CornerRadius);
        }
        finally
        {
            window.Close();
            application.Styles.Remove(styles);
            application.Resources.MergedDictionaries.Remove(resources);
        }
        return Task.CompletedTask;
    });

    [Fact]
    public Task Overlay_UsesConfiguredFluentAccentForBothThemeVariants() => uiThread.RunAsync(() =>
    {
        var application = Application.Current!;
        var originalTheme = application.Styles.OfType<FluentTheme>().Single();
        var originalVariant = application.RequestedThemeVariant;
        var darkAccent = Color.Parse("#F99AC6");
        var lightAccent = Color.Parse("#2468B2");
        var theme = new FluentTheme
        {
            Palettes =
            {
                [ThemeVariant.Dark] = new ColorPaletteResources { Accent = darkAccent },
                [ThemeVariant.Light] = new ColorPaletteResources { Accent = lightAccent },
            },
        };
        var resourcesUri = new Uri("avares://Okisioli.Teacups.UI.Themes.Avalonia/Themes/FluentResources.axaml");
        var resources = new ResourceInclude(resourcesUri) { Source = resourcesUri };
        var accent = new TextBlock { Text = "Accent" };
        accent.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("TeacupsAccentBrush"));
        var window = new Window
        {
            Content = accent,
            Width = 320,
            Height = 240,
            ShowActivated = false,
            ShowInTaskbar = false,
            Opacity = 0,
        };

        application.Styles.Remove(originalTheme);
        application.Styles.Add(theme);
        application.Resources.MergedDictionaries.Add(resources);
        try
        {
            application.RequestedThemeVariant = ThemeVariant.Dark;
            window.Show();
            window.UpdateLayout();
            Assert.Equal(darkAccent, Assert.IsAssignableFrom<ISolidColorBrush>(accent.Foreground).Color);

            application.RequestedThemeVariant = ThemeVariant.Light;
            window.UpdateLayout();
            Assert.Equal(lightAccent, Assert.IsAssignableFrom<ISolidColorBrush>(accent.Foreground).Color);

            application.RequestedThemeVariant = ThemeVariant.Dark;
            window.UpdateLayout();
            Assert.Equal(darkAccent, Assert.IsAssignableFrom<ISolidColorBrush>(accent.Foreground).Color);
        }
        finally
        {
            window.Close();
            application.Resources.MergedDictionaries.Remove(resources);
            application.Styles.Remove(theme);
            application.Styles.Add(originalTheme);
            application.RequestedThemeVariant = originalVariant;
        }
        return Task.CompletedTask;
    });
}
