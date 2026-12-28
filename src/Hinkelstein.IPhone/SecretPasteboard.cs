namespace Hinkelstein.IPhone;

internal static class SecretPasteboard
{
    // iOS clears it by itself, and it does not travel to the user's other Apple devices.
    public static void Copy(string secret, TimeSpan lifetime)
    {
        using var text = new NSString(secret);
        using var item = NSDictionary<NSString, NSObject>.FromObjectsAndKeys([text], [new NSString("public.utf8-plain-text")], 1);
        UIPasteboard.General.SetItems([item], new UIPasteboardOptions { LocalOnly = true, ExpirationDate = NSDate.FromTimeIntervalSinceNow(lifetime.TotalSeconds) });
    }
}
