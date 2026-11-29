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
        var accepted = await dialogService.ShowDialogAsync<DialogViewModel, DialogView>(
            new DialogViewModel(), modal: ModalDialog.IsChecked == true);
        DialogResultText.Text = accepted ? "Dialog accepted." : "Dialog cancelled.";
    }
}
