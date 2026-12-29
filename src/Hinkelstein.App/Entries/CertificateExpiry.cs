using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.App.Entries;

internal static class CertificateExpiry
{
    private static readonly TimeSpan Notice = TimeSpan.FromDays(30);

    public static string Warn(Entry entry)
    {
        var now = TimeProvider.System.GetUtcNow();
        return KeyPair.ExpiryOf(entry.Certificate) switch
        {
            { } expiry when expiry <= now => Texts.Format("certificate.expired", Texts.Date(expiry)),
            { } expiry when expiry - now <= Notice => Texts.Format("certificate.expires", Texts.Date(expiry)),
            _ => string.Empty,
        };
    }
}
