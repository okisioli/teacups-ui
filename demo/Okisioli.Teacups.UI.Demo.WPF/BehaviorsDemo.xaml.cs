using System.Windows.Controls;
using System.Windows.Input;

namespace Okisioli.Teacups.UI.Demo.WPF;

public partial class BehaviorsDemo : UserControl
{
    private int longPressCount;

    public BehaviorsDemo()
    {
        LongPressCommand = new DelegateCommand(_ => LongPressResult.Text = $"Long presses: {++longPressCount}");
        ListBoxDoubleClickCommand = new DelegateCommand(item => ListBoxDoubleClickResult.Text = $"Double-clicked: {item}");
        TextBoxSubmitCommand = new DelegateCommand(text => TextBoxSubmitResult.Text = $"Submitted: \"{text}\"");
        TagSubmitCommand = new DelegateCommand(tag => TagSubmitResult.Text = $"Last tag: \"{tag}\"");

        InitializeComponent();
        DataContext = this;
    }

    public IReadOnlyList<string> DemoItems { get; } = ["First item", "Second item", "Third item"];

    public ICommand LongPressCommand { get; }

    public ICommand ListBoxDoubleClickCommand { get; }

    public ICommand TextBoxSubmitCommand { get; }

    public ICommand TagSubmitCommand { get; }

    private sealed class DelegateCommand(Action<object?> execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => execute(parameter);
    }
}
