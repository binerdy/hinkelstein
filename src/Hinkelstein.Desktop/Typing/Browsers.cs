namespace Hinkelstein.Desktop.Typing;

internal static class Browsers
{
    private static readonly HashSet<string> Names =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "chrome", "chromium", "msedge", "edge", "firefox", "brave", "opera", "vivaldi", "arc", "librewolf", "iexplore", "zen", "epiphany", "falkon", "konqueror",
    ];

    // Linux names the maker or the version too, as in google-chrome or org.mozilla.firefox.
    public static bool Include(string program) => program.Split('-', '.', ' ').Any(Names.Contains);
}
