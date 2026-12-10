namespace Okisioli.Teacups.UI.Core;

/// <summary>Lets a standard dialog body validate or save before the positive action closes the dialog.</summary>
public interface IValidatingDialogViewModel : IDialogViewModel
{
    /// <summary>Attempts to accept the dialog in response to its standard positive button.</summary>
    /// <returns>True to accept the dialog, or false to leave it open.</returns>
    /// <remarks>
    /// The host waits for this attempt before allowing another positive action. Other actions and
    /// dismissal can still close the dialog. An exception faults the dialog task if it is still open.
    /// The view model can expose validation feedback to its view before returning false.
    /// </remarks>
    Task<bool> TryAcceptAsync();
}
