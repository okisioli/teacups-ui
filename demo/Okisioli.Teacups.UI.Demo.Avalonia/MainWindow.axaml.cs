using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Okisioli.Teacups.UI.Core;
using System.Windows.Input;

namespace Okisioli.Teacups.UI.Demo.Avalonia;

public partial class MainWindow : UserControl
{
    private readonly IDialogService? dialogService;
    private readonly IPopupService? popupService;

    public MainWindow()
        : this(null, null)
    {
    }

    public MainWindow(IDialogService? dialogService, IPopupService? popupService)
    {
        this.dialogService = dialogService;
        this.popupService = popupService;
        DemoItems = ["First item", "Second item", "Third item"];
        LongPressCommand = new DelegateCommand(_ => LongPressResult.Text = "Long press detected.");
        ListBoxDoubleClickCommand = new DelegateCommand(item => ListBoxDoubleClickResult.Text = $"Double-clicked: {item}");
        TextBoxSubmitCommand = new DelegateCommand(text => TextBoxSubmitResult.Text = $"Submitted: \"{text}\"");
        TagSubmitCommand = new DelegateCommand(tag => TagSubmitResult.Text = $"Last tag: \"{tag}\"");

        DataContext = this;
        InitializeComponent();
    }

    public IReadOnlyList<string> DemoItems { get; }

    public IReadOnlyList<HorizontalAlignment> GamepadAlignments { get; } =
        [HorizontalAlignment.Center, HorizontalAlignment.Left, HorizontalAlignment.Right];

    public IReadOnlyList<Dock> DrawerPlacements { get; } = [Dock.Bottom, Dock.Left, Dock.Top, Dock.Right];
    public IReadOnlyList<HorizontalAlignment> DrawerHorizontalAlignments { get; } =
        [HorizontalAlignment.Stretch, HorizontalAlignment.Left, HorizontalAlignment.Center, HorizontalAlignment.Right];
    public IReadOnlyList<VerticalAlignment> DrawerVerticalAlignments { get; } =
        [VerticalAlignment.Stretch, VerticalAlignment.Top, VerticalAlignment.Center, VerticalAlignment.Bottom];
    public ICommand LongPressCommand { get; }

    public ICommand ListBoxDoubleClickCommand { get; }

    public ICommand TextBoxSubmitCommand { get; }

    public ICommand TagSubmitCommand { get; }

    public bool CanShowDialog => dialogService is not null;

    public bool CanShowPopup => popupService is not null;

    public string DialogResult { get; private set; } = "No dialog result yet.";

    private void OnShowDrawerSheetClick(object? sender, RoutedEventArgs args)
    {
        if (DrawerPlacement.SelectedItem is Dock placement)
        {
            DemoDrawerSheet.Placement = placement;
        }

        DemoDrawerSheet.SheetHorizontalAlignment =
            DrawerHorizontalAlignment.SelectedItem is HorizontalAlignment horizontal ? horizontal : HorizontalAlignment.Stretch;
        DemoDrawerSheet.SheetVerticalAlignment =
            DrawerVerticalAlignment.SelectedItem is VerticalAlignment vertical ? vertical : VerticalAlignment.Stretch;
        DemoDrawerSheet.SheetMinWidth = (double)(DrawerMinWidth.Value ?? 0);
        DemoDrawerSheet.SheetMinHeight = (double)(DrawerMinHeight.Value ?? 0);
        DemoDrawerSheet.IsExpanded = true;
    }

    private void OnCloseDrawerSheetClick(object? sender, RoutedEventArgs args)
    {
        DemoDrawerSheet.IsExpanded = false;
    }

    private async void OnShowDialogClick(object? sender, RoutedEventArgs args)
    {
        if (dialogService is null)
        {
            return;
        }

        var fullScreen = FullScreenDialog.IsChecked == true;
        var modal = ModalDialog.IsChecked == true;
        var viewModel = new DialogViewModel { IsFullScreen = fullScreen };
        var result = fullScreen
            ? await dialogService.ShowFullScreenDialogAsync<DialogViewModel, DialogView>(viewModel)
            : await dialogService.ShowDialogAsync("Custom dialog",
                dialog => dialog.View<DialogViewModel, DialogView>(viewModel).Confirm("Confirm").Cancel("Cancel"), modal);
        ShowDialogResult(result.Choice.ToString());
    }

    private async void OnShowDefaultDialogClick(object? sender, RoutedEventArgs args) =>
        await ShowBuiltInDialogAsync("Settings saved", "Your notification preferences have been saved.");

    private async void OnShowThreeButtonDialogClick(object? sender, RoutedEventArgs args) =>
        await ShowBuiltInDialogAsync("Unsaved changes", "Save your changes before closing?",
            dialog => dialog.Confirm("Save").Cancel("Cancel").Alternative("Discard"));

    private async void OnShowInputDialogClick(object? sender, RoutedEventArgs args) =>
        await ShowBuiltInDialogAsync("Rename project", "Enter a new project name.",
            dialog => dialog.WithInput("Sample project").Confirm("Rename").Cancel("Cancel"));

    private async Task ShowBuiltInDialogAsync(string title, string message, Action<DialogBuilder>? configure = null)
    {
        if (dialogService is null)
        {
            return;
        }

        var result = await dialogService.ShowDialogAsync(title, dialog =>
        {
            dialog.Message(message);
            configure?.Invoke(dialog);
        }, modal: ModalDialog.IsChecked == true);
        ShowDialogResult(result.InputText is { } text
            ? $"{result.Choice} · Entered text: \"{text}\""
            : result.Choice.ToString());
    }

    private void ShowDialogResult(string result)
    {
        DialogResult = result;
        DataContext = null;
        DataContext = this;
    }

    private void OnPlayCircularProgressAnimation(object? sender, RoutedEventArgs args)
    {
        if (!CircularProgressSettings.IsEnabled || TopLevel.GetTopLevel(this) is not { } topLevel)
            return;

        const double secondsPerLeg = 2;
        const int pulsesPerLeg = 3;
        var maximumThickness = MaximumPulseThickness.Value;
        var minimumThickness = Math.Min(MinimumPulseThickness.Value, maximumThickness);
        TimeSpan? legStartedAt = null;
        var returning = false;

        CircularProgressSettings.IsEnabled = false;
        DemoProgress.Value = 0;
        CircularProgress.SetReverse(DemoProgress, false);
        CircularProgress.SetRingThickness(DemoProgress, minimumThickness);
        topLevel.RequestAnimationFrame(UpdateFrame);

        void UpdateFrame(TimeSpan frameTime)
        {
            if (TopLevel.GetTopLevel(this) != topLevel)
            {
                CircularProgressSettings.IsEnabled = true;
                return;
            }

            legStartedAt ??= frameTime;
            var fraction = Math.Clamp((frameTime - legStartedAt.Value).TotalSeconds / secondsPerLeg, 0, 1);
            var pulse = (1 - Math.Cos(Math.Tau * pulsesPerLeg * fraction)) / 2;

            // Shrinking the clockwise arc moves its endpoint counterclockwise from the same starting point.
            DemoProgress.Value = 100 * (returning ? 1 - fraction : fraction);
            CircularProgress.SetRingThickness(DemoProgress, minimumThickness + (maximumThickness - minimumThickness) * pulse);

            if (fraction == 1)
            {
                if (returning)
                {
                    CircularProgressSettings.IsEnabled = true;
                    return;
                }

                returning = true;
                legStartedAt = frameTime;
            }

            topLevel.RequestAnimationFrame(UpdateFrame);
        }
    }

    private void OnGamepadModeChanged(object? sender, RoutedEventArgs args)
    {
        if (DemoGamepad is { } preview && sender is RadioButton { IsChecked: true })
        {
            preview.SelectionMode = sender == TwoChoiceMode
                ? GamepadButtonSelectionMode.TwoChoice
                : GamepadButtonSelectionMode.ThreeChoice;
        }
    }

    private void OnGamepadButtonConfirmed(object? sender, GamepadButtonConfirmedEventArgs args)
    {
        GamepadResult.Text = $"Selected {args.Selection}.";
    }

    private void OnGamepadButtonCancelled(object? sender, EventArgs args)
    {
        GamepadResult.Text = "Gesture cancelled.";
    }

    private void OnShowToastClick(object? sender, RoutedEventArgs args)
    {
        popupService?.ShowToast("Settings saved.");
    }

    private void OnShowSnackbarClick(object? sender, RoutedEventArgs args)
    {
        if (popupService is { } service)
        {
            service.ShowSnackbar("Item removed.", "Undo", () => service.ShowToast("Item restored."));
        }
    }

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
