namespace Hinkelstein.IPhone;

internal static class Screen
{
    public static UIWindow? Window => UIApplication.SharedApplication.ConnectedScenes
        .OfType<UIWindowScene>()
        .SelectMany(scene => scene.Windows)
        .FirstOrDefault();
}
