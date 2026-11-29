using System.Windows;
using System.Windows.Controls;

namespace Okisioli.Teacups.UI.Core.WPF;

internal sealed class BuiltInDialogView : UserControl
{
    public BuiltInDialogView(BuiltInDialog dialog)
    {
        var body = new StackPanel { Margin = new Thickness(20), MinWidth = 240, MaxWidth = 440 };
        body.Children.Add(new ScrollViewer
        {
            MaxHeight = 240,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new TextBlock { Text = dialog.Message, TextWrapping = TextWrapping.Wrap }
        });

        if (dialog.InputText is { } initialInput)
        {
            var input = new TextBox { Text = initialInput, Margin = new Thickness(0, 12, 0, 0) };
            input.TextChanged += (_, _) => dialog.InputText = input.Text;
            body.Children.Add(input);
            Loaded += (_, _) => input.Focus();
        }

        var actions = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 12, 0, 0)
        };
        foreach (var (choice, label) in dialog.Buttons)
        {
            var button = new Button
            {
                Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap },
                IsDefault = choice == DialogChoice.Positive,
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
