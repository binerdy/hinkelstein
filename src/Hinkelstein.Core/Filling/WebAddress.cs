namespace Hinkelstein.Core.Filling;

// Decides whether a saved address may be filled into a page. When in doubt, it may not.
public static class WebAddress
{
    public const string AndroidScheme = "android";

    private const string OptionalPrefix = "www.";

    public static bool Matches(string savedAddresses, string page) =>
        Uri.TryCreate(page, UriKind.Absolute, out var visited)
        && savedAddresses.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Any(saved => IsSamePlace(saved, visited));

    public static string OfAndroidApp(string package) => $"{AndroidScheme}://{package}";

    public static string HostOf(string address) => Parse(address)?.IdnHost ?? address;

    // Without HTTPS anyone on the network could pose as the website.
    public static bool IsProtected(string page) =>
        Uri.TryCreate(page, UriKind.Absolute, out var visited) && IsProtected(visited);

    private static bool IsSamePlace(string savedAddress, Uri visited)
    {
        if (Parse(savedAddress) is not { } saved)
        {
            return false;
        }

        if (saved.Scheme == AndroidScheme || visited.Scheme == AndroidScheme)
        {
            return saved.Scheme == visited.Scheme && saved.IdnHost == visited.IdnHost;
        }

        return IsProtected(visited) && saved.Port == visited.Port && IsSameHost(WithoutPrefix(saved.IdnHost), visited);
    }

    private static bool IsSameHost(string saved, Uri visited) =>
        visited.IdnHost == saved
        || (visited.HostNameType == UriHostNameType.Dns
            && saved.Contains('.', StringComparison.Ordinal)
            && visited.IdnHost.EndsWith($".{saved}", StringComparison.Ordinal));

    private static bool IsProtected(Uri visited) => visited.Scheme == Uri.UriSchemeHttps || visited.IsLoopback;

    private static Uri? Parse(string address)
    {
        var complete = address.Contains("://", StringComparison.Ordinal) ? address : $"https://{address}";
        return Uri.TryCreate(complete, UriKind.Absolute, out var uri) && uri.IdnHost.Length > 0 ? uri : null;
    }

    private static string WithoutPrefix(string host) =>
        host.StartsWith(OptionalPrefix, StringComparison.Ordinal) ? host[OptionalPrefix.Length..] : host;
}
