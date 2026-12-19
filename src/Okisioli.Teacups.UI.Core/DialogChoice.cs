namespace Okisioli.Teacups.UI.Core;

/// <summary>Identifies the action that ended a dialog.</summary>
public enum DialogChoice
{
    /// <summary>The dialog ended without a button selection.</summary>
    Dismissed,

    /// <summary>The primary button was selected.</summary>
    Confirm,

    /// <summary>The cancel button was selected.</summary>
    Cancel,

    /// <summary>The alternative button was selected.</summary>
    Alternative
}
