namespace Okisioli.Teacups.UI.Core;

/// <summary>Identifies the action that ended a dialog.</summary>
public enum DialogChoice
{
    /// <summary>The dialog ended without a button selection.</summary>
    Dismissed,

    /// <summary>The primary button was selected.</summary>
    Positive,

    /// <summary>The secondary button was selected.</summary>
    Negative,

    /// <summary>The additional button was selected.</summary>
    Neutral
}
