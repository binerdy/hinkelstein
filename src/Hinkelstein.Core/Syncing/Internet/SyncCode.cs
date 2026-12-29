using Hinkelstein.Core.Foundation.Tunnels;

namespace Hinkelstein.Core.Syncing.Internet;

// Where a linked device can be reached right now. No secret: only linked devices get an answer there.
public sealed record SyncCode(IReadOnlyList<string> Addresses, int Port, string Device, string Tunnel)
{
    private const string Prefix = "HINKELSTEINSYNC1";
    private const int PartCount = 5;

    public static SyncCode? Parse(string text)
    {
        var parts = text.Trim().Split('/');
        var isCode = parts.Length == PartCount && parts[0].Equals(Prefix, StringComparison.OrdinalIgnoreCase);
        return isCode && ushort.TryParse(parts[2], out var port) && (parts[4].Length == 0 || QuickTunnel.IsHost(parts[4]))
            ? new SyncCode(parts[1].Split('+', StringSplitOptions.RemoveEmptyEntries), port, parts[3], parts[4])
            : null;
    }

    // Capital letters make for a coarser QR code that cameras read more easily.
    public string Print() => string.Join('/', Prefix, string.Join('+', this.Addresses), this.Port, this.Device, this.Tunnel.ToUpperInvariant());
}
