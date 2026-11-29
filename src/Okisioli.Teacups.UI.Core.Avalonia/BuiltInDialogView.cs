using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace Okisioli.Teacups.UI.Core.Avalonia;

internal sealed class BuiltInDialogView : UserControl
{
    public BuiltInDialogView(BuiltInDialog dialog)
    {
        var body = new StackPanel { Margin = new Thickness(20), MinWidth = 240, MaxWidth = 440, Spacing = 12 };
        body.Children.Add(new TextBlock
        {
            Text = dialog.Title,
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });
        body.Children.Add(new ScrollViewer
        {
            MaxHeight = 240,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new TextBlock { Text = dialog.Message, TextWrapping = TextWrapping.Wrap }
        });

        if (dialog.InputText is { } initialInput)
        {
            var input = new TextBox { Text = initialInput };
            input.PropertyChanged += (_, args) =>
            {
                if (args.Property == TextBox.TextProperty)
                    dialog.InputText = input.Text ?? string.Empty;
            };
            body.Children.Add(input);
            Loaded += (_, _) => input.Focus();
        }

        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var (choice, label) in dialog.Buttons)
        {
            var button = new Button
            {
                Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap },
                IsDefault = choice == DialogChoice.Positive,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                MinWidth = 72,
                MaxWidth = 420,
                Margin = new Thickness(4),
                Padding = new Thickness(12, 4, 12, 4)
            };
            button.Click += (_, _) => dialog.Choose(choice);
            actions.Children.Add(button);
        }

        body.Children.Add(actions);
        Content = body;
    }
}
