using Avalonia;
using Hinkelstein.Desktop.Windows;
using Velopack;

namespace Hinkelstein.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var setup = VelopackApp.Build().SetAutoApplyOnStartup(false);
        if (OperatingSystem.IsWindows())
        {
            setup.OnAfterInstallFastCallback(_ => CommandPath.Add()).OnBeforeUninstallFastCallback(_ => CommandPath.Remove());
        }

        setup.Run();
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
