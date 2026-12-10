using Avalonia;
using Avalonia.Browser;

namespace Okisioli.Teacups.UI.Demo.Avalonia.Browser;

internal static class Program
{
    private static async Task Main()
    {
        try
        {
            await AppBuilder.Configure<App>()
                .LogToTrace()
                .StartBrowserAppAsync("demo");
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            throw;
        }
    }
}
