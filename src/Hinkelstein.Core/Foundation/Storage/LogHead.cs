using System.Security.Cryptography;
using System.Text;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;

namespace Hinkelstein.Core.Foundation.Storage;

internal sealed record LogHead(Certificate Certificate, int Length, ReadOnlyMemory<byte> Chain, ReadOnlyMemory<byte> Signature)
{
    private const string Context = "log head";

    public static ReadOnlyMemory<byte> StartOfChain { get; } = new byte[SHA512.HashSizeInBytes];

    public static byte[] Extend(ReadOnlySpan<byte> chain, SealedChange change) => SHA512.HashData([.. chain, .. change.Digest.Span]);

    public static LogHead Sign(HybridSigningKey device, Certificate certificate, string database, int length, byte[] chain) =>
        new(certificate, length, chain, device.Sign(Statement(certificate.Person, database, length, chain), Context));

    public bool IsValidFor(string database) =>
        this.Certificate.IsValid
        && HybridSigningKey.Verify(
            this.Certificate.DeviceKey.Span, Statement(this.Certificate.Person, database, this.Length, this.Chain.Span), this.Signature.Span, Context);

    // The device names its person itself. Otherwise someone passing the log on could claim the device as their own.
    private static byte[] Statement(string person, string database, int length, ReadOnlySpan<byte> chain) =>
        [.. Encoding.UTF8.GetBytes($"{person}\n{database}\n{length}\n"), .. chain];
}
