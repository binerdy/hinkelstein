namespace Hinkelstein.Android.Filling;

internal static class KnownBrowsers
{
    private static readonly HashSet<string> Packages =
    [
        "com.android.chrome",
        "com.chrome.beta",
        "com.brave.browser",
        "com.duckduckgo.mobile.android",
        "com.microsoft.emmx",
        "com.opera.browser",
        "com.sec.android.app.sbrowser",
        "com.vivaldi.browser",
        "org.chromium.chrome",
        "org.cromite.cromite",
        "org.mozilla.fenix",
        "org.mozilla.firefox",
        "org.mozilla.firefox_beta",
        "org.mozilla.focus",
    ];

    public static bool Include(string package) => Packages.Contains(package);
}
