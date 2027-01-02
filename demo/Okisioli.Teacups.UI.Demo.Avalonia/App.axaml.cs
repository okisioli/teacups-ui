using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Okisioli.Teacups.UI.Controls.Avalonia;
using Okisioli.Teacups.UI.Core.Avalonia;

namespace Okisioli.Teacups.UI.Demo.Avalonia;

public partial class App : Application
{
    private const double MinWindowWidth = 320;
    private const double MinWindowHeight = 480;
    private const double MaxCanvasWidth = 1024;
    private const double MaxCanvasHeight = 900;

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Window
            {
                Content = CreateDemoView(),
                Width = 405,
                Height = 720,
                MinWidth = MinWindowWidth,
                MinHeight = MinWindowHeight,
                MaxWidth = MaxCanvasWidth,
                MaxHeight = MaxCanvasHeight,
                Title = "Teacups UI demo"
            };
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            singleView.MainView = new Grid
            {
                Classes = { "demo-host" },
                Children = { CreateDemoView() }
            };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static RootView CreateDemoView()
    {
        var root = new RootView
        {
            MaxWidth = MaxCanvasWidth,
            MaxHeight = MaxCanvasHeight,
            ClipToBounds = true,
            Classes = { "demo-canvas" }
        };
        var dialogService = new DialogService(
            root.DialogNavigationPage, root.DialogSheet);
        var popupService = new PopupService(root);
        root.MainContent = new MainWindow(dialogService, popupService);
        return root;
    }
}
