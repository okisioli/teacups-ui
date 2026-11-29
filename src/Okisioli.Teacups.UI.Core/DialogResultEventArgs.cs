namespace Okisioli.Teacups.UI.Core;

/// <summary>Carries the requested outcome of a dialog.</summary>
/// <param name="result"><see langword="true"/> to accept the dialog or <see langword="false"/> to cancel it.</param>
public sealed class DialogResultEventArgs(bool result) : EventArgs
{
    /// <summary>Gets whether the dialog should be accepted.</summary>
    public bool Result { get; } = result;
}
