using Android.Content;
using Android.OS;

namespace Hinkelstein.Android;

internal static class SecretClip
{
    // ClipDescription.EXTRA_IS_SENSITIVE; the constant itself needs Android 13, the mark does no harm before.
    private const string IsSensitive = "android.content.extra.IS_SENSITIVE";

    public static void Copy(Context context, string secret, TimeSpan lifetime)
    {
        var clipboard = (ClipboardManager)context.GetSystemService(Context.ClipboardService)!;
        var clip = ClipData.NewPlainText(string.Empty, secret)!;
        var marks = new PersistableBundle();
        marks.PutBoolean(IsSensitive, true);
        clip.Description!.Extras = marks;
        clipboard.PrimaryClip = clip;
        _ = ClearLaterAsync(clipboard, lifetime);
    }

    // Apps in the background cannot look into the clipboard, so this clears without checking what is in it.
    private static async Task ClearLaterAsync(ClipboardManager clipboard, TimeSpan lifetime)
    {
        await Task.Delay(lifetime);
        clipboard.ClearPrimaryClip();
    }
}
