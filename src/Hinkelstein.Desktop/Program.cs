using Avalonia;
using Velopack;

namespace Hinkelstein.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build().SetAutoApplyOnStartup(false).Run();
        using var instance = SingleInstance.TryClaim();
        if (instance is null)
        {
            return;
        }

        DesktopApp.CreatePlatform = () => new DesktopPlatform(instance);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // The previewer of the editor calls this by name.
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<DesktopApp>().UsePlatformDetect().WithInterFont();
}
