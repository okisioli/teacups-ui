namespace Okisioli.Teacups.UI.Core;

/// <summary>Represents a view model that can request that its dialog close.</summary>
public interface IDialogViewModel
{
    /// <summary>Occurs when the view model requests acceptance or cancellation of the open dialog.</summary>
    event EventHandler<DialogResultEventArgs>? CloseRequested;
}
