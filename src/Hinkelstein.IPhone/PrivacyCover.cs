namespace Hinkelstein.IPhone;

// iOS takes a picture of the app for the app switcher. It shows this cover instead of the vault.
internal static class PrivacyCover
{
    private static UIView? cover;

    public static void Show()
    {
        if (cover is not null || Screen.Window is not { } window)
        {
            return;
        }

        cover = new UIView(window.Bounds)
        {
            AutoresizingMask = UIViewAutoresizing.FlexibleDimensions,
            BackgroundColor = UIColor.SystemBackground,
        };
        window.AddSubview(cover);
    }

    public static void Hide()
    {
        cover?.RemoveFromSuperview();
        cover?.Dispose();
        cover = null;
    }
}
