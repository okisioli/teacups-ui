namespace Okisioli.Teacups.UI.Controls.Avalonia;

/// <summary>Determines which choices a <see cref="GamepadButton"/> can confirm.</summary>
public enum GamepadButtonSelectionMode
{
    /// <summary>Offers left, center, and right choices.</summary>
    ThreeChoice,

    /// <summary>Offers left and right choices with no default selection.</summary>
    TwoChoice
}
