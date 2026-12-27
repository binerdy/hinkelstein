using Android.Content.PM;
using Android.Views;

namespace Hinkelstein.Android;

internal static class SecretWindow
{
    // Keeps the vault out of screenshots, screen recordings and the list of recent apps.
    public static void Protect(Activity activity)
    {
        if (!activity.ApplicationInfo!.Flags.HasFlag(ApplicationInfoFlags.Debuggable))
        {
            activity.Window!.SetFlags(WindowManagerFlags.Secure, WindowManagerFlags.Secure);
        }
    }
}
