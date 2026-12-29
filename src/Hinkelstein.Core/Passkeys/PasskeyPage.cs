using System.Net;
using Hinkelstein.Core.Filling;

namespace Hinkelstein.Core.Passkeys;

// Who asks for a passkey. A browser names the page and may have written the client data already; an app speaks for itself.
public sealed record PasskeyPage(string Origin)
{
    // Sites that belong to many people at once are kept apart by the browser; here a dot has to do.
    private const char Separator = '.';

    // SHA-256 of the client data, if the browser keeps them to itself.
    public ReadOnlyMemory<byte>? ClientDataHash { get; init; }

    public string Host => WebAddress.HostOf(this.Origin);

    internal bool IsWebsite => this.Origin.Contains("://", StringComparison.Ordinal);

    // A page speaks for its own host and for the hosts above it. What an app claims is checked by the website, which knows its apps.
    internal string? SiteFor(string? wished)
    {
        if (!this.IsWebsite)
        {
            return wished;
        }

        if (!WebAddress.IsProtected(this.Origin) || IPAddress.TryParse(this.Host, out _))
        {
            return null;
        }

        var site = wished is { Length: > 0 } ? wished : this.Host;
        var isAbove = site.Contains(Separator, StringComparison.Ordinal) && this.Host.EndsWith($"{Separator}{site}", StringComparison.Ordinal);
        return site == this.Host || isAbove ? site : null;
    }
}
