using Avalonia;

namespace SppModManager;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (Updates.Installer.HandleArguments(args)) return;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
