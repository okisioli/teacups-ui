using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Okisioli.Teacups.UI.Core.Avalonia;

internal sealed partial class ChoiceDialogView : UserControl
{
    private int? selectedIndex;
    private bool closed;

    public ChoiceDialogView() => InitializeComponent();

    public ChoiceDialogView(IEnumerable<string> labels) : this()
    {
        var groupName = Guid.NewGuid().ToString();
        Options.ItemsSource = labels.Select((label, index) => new ChoiceOption(index, label, groupName)).ToArray();
    }

    public int? ResultIndex { get; private set; }

    private void SelectOption(object? sender, RoutedEventArgs args)
    {
        if (sender is not RadioButton { IsChecked: true, Tag: int index } || DataContext is not BuiltInDialog dialog)
            return;

        selectedIndex = index;
        Positive.IsEnabled = true;
        if (!dialog.HasPositive && !dialog.HasNegative && !dialog.HasNeutral)
            Close(dialog, DialogChoice.Positive);
    }

    private void Choose(object? sender, RoutedEventArgs args)
    {
        if (DataContext is BuiltInDialog dialog && sender is Button { Tag: DialogChoice choice })
            Close(dialog, choice);
    }

    private void Close(BuiltInDialog dialog, DialogChoice choice)
    {
        if (closed)
            return;

        closed = true;
        ResultIndex = selectedIndex;
        dialog.Choose(choice);
    }
}

internal sealed record ChoiceOption(int Index, string Label, string GroupName);
