using Avalonia;

namespace PteFloatingSentence.Mac;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        using var instance = MacSingleInstanceGuard.TryAcquire();
        if (instance is null) return;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
