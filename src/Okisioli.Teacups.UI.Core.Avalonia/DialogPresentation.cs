namespace Okisioli.Teacups.UI.Core.Avalonia;

/// <summary>Specifies the host for standard Avalonia dialogs.</summary>
public enum DialogPresentation
{
    /// <summary>Use the shell's centered drawer sheet.</summary>
    DrawerSheet,

    /// <summary>Use an owned desktop window or a full-screen page in a single-view app.</summary>
    Platform
}
