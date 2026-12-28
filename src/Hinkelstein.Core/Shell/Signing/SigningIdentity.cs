using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Shell.Signing;

internal sealed class SigningIdentity
{
    private readonly PrivateKey key;

    private SigningIdentity(Database database, Entry entry, PrivateKey key, IReadOnlyList<ReadOnlyMemory<byte>> certificates)
    {
        this.key = key;
        this.Database = database;
        this.Offer = new OfferedKey(entry.Id, entry.Title, key.ExportPublic(), certificates);
    }

    public Database Database { get; }

    public OfferedKey Offer { get; }

    // Keys without a certificate, such as those for SSH, stay out of reach: here a program may sign whatever it likes.
    public static IReadOnlyList<SigningIdentity> AllIn(OpenVault vault) =>
        [.. vault.Databases.All.SelectMany(database => database.Entries
            .Where(entry => entry.Kind == EntryKind.KeyPair && entry.Certificate.Length > 0)
            .Select(entry => TryCreate(database, entry))
            .OfType<SigningIdentity>())];

    public ReadOnlyMemory<byte>? TrySign(SignatureRequest request)
    {
        try
        {
            return request.Scheme == SignatureScheme.Ed25519
                ? this.key.Sign("Ed25519", request.Data.Span)
                : this.key.SignHash(request.Data.Span, new HashAlgorithmName(request.Hash), request.Scheme == SignatureScheme.RsaPss);
        }
        catch (Exception exception) when (exception is CryptographicException or ArgumentException)
        {
            return null;
        }
    }

    private static SigningIdentity? TryCreate(Database database, Entry entry)
    {
        try
        {
            var key = PrivateKey.Read(entry.PrivateKey);
            var certificates = CertificateChain.Read(entry.Certificate);
            return certificates.BelongsTo(key) ? new SigningIdentity(database, entry, key, certificates.Export()) : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
