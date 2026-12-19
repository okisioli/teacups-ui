using System.Windows;
using System.Windows.Input;

namespace Okisioli.Teacups.UI.Core.WPF;

internal sealed class DialogWindow : Window
{
    public DialogWindow(bool modal)
    {
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        KeyDown += (_, args) =>
        {
            if (args.Key != Key.Escape)
                return;

            args.Handled = true;
            if (!modal)
                Close();
        };
    }
}
