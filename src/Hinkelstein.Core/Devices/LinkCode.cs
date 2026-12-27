using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Devices;

// The content of the QR code: where to connect, whose key to expect there, and a secret that works once.
internal sealed record LinkCode(IReadOnlyList<string> Addresses, int Port, string Device, SecretBytes Secret)
{
    private const string Prefix = "HINKELSTEIN1";
    private const int PartCount = 5;

    public static LinkCode? Parse(string text)
    {
        var parts = text.Trim().Split('/');
        if (parts.Length != PartCount || !parts[0].Equals(Prefix, StringComparison.OrdinalIgnoreCase) || !ushort.TryParse(parts[2], out var port))
        {
            return null;
        }

        var secret = Fingerprint.Decode(parts[4], KeyDerivation.KeySize);
        return secret is null ? null : new LinkCode(parts[1].Split('+'), port, parts[3], SecretBytes.TakeOver(secret));
    }

    // Capital letters and digits only, which makes for a coarser QR code that cameras read more easily.
    public string Print() => string.Join('/', Prefix, string.Join('+', this.Addresses), this.Port, this.Device, Fingerprint.Encode(this.Secret.Span));
}
