using Okisioli.Teacups.UI.Core;

namespace Okisioli.Teacups.UI.Demo.Avalonia;

public sealed class DialogViewModel : IDialogViewModel
{
    public bool IsFullScreen { get; init; }

    public event EventHandler<DialogResultEventArgs>? CloseRequested;

    public void Confirm() => CloseRequested?.Invoke(this, new DialogResultEventArgs(true));

    public void Cancel() => CloseRequested?.Invoke(this, new DialogResultEventArgs(false));
}
