using Avalonia;

namespace Galtrader.ClientGui;

/// <summary>
/// Graphical terminal for the Galactic Trader server, built with Avalonia so the same
/// program runs on Windows, Linux and macOS.
/// Usage: Galtrader.ClientGui [host[:port]]   (default localhost:6417)
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0 && (args[0] == "-h" || args[0] == "--help"))
        {
            Console.WriteLine("Galtrader.ClientGui [host[:port]]");
            return 0;
        }
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
