using System.Windows;
using Okisioli.Teacups.UI.Core;
using Okisioli.Teacups.UI.Core.WPF;

namespace Okisioli.Teacups.UI.Demo.WPF;

public partial class MainWindow : Window
{
    private readonly IDialogService dialogService;

    public MainWindow()
    {
        InitializeComponent();
        dialogService = new DialogService(Dispatcher);
    }

    private async void OnShowDialogClick(object sender, RoutedEventArgs args)
    {
        var result = await dialogService.ShowDialogAsync("Custom dialog", dialog => dialog
            .View<DialogViewModel, DialogView>(new DialogViewModel()).Positive("Confirm").Negative("Cancel"),
            modal: ModalDialog.IsChecked == true);
        DialogResultText.Text = result.Choice.ToString();
    }

    private async void OnShowInputDialogClick(object sender, RoutedEventArgs args)
    {
        var result = await dialogService.ShowDialogAsync("Rename project", dialog => dialog.Message("Enter a new project name.")
            .WithInput("Sample project").Positive("Rename").Negative("Cancel"),
            modal: ModalDialog.IsChecked == true);
        DialogResultText.Text = result.InputText is { } text
            ? $"{result.Choice} · Entered text: \"{text}\""
            : result.Choice.ToString();
    }
}
