using Avalonia;
using Avalonia.iOS;

namespace Hinkelstein.IPhone;

// iOS finds this class by its name.
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711", Justification = "This is what iOS calls it.")]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1812", Justification = "iOS creates it.")]
[Register("AppDelegate")]
internal sealed class AppDelegate : AvaloniaAppDelegate<App.App>
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        var platform = new PhonePlatform();
        platform.Entered += (_, _) => Return();
        App.App.CreatePlatform = () => platform;
        return base.CustomizeAppBuilder(builder).WithInterFont();
    }

    // iOS takes the network connections away from an app in the background.
    private static void Return()
    {
        if (Application.Current is App.App app)
        {
            app.ShowAgain();
            _ = app.Workspace?.RenewSyncAsync();
        }
    }
}
