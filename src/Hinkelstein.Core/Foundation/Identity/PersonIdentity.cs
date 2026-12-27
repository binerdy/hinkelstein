using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.Identity;

internal sealed class PersonIdentity : IDisposable
{
    private readonly SecretBytes seed;

    public PersonIdentity(SecretBytes seed)
    {
        this.seed = seed;
        using var signing = KeyDerivation.Derive(seed.Span, "hinkelstein/person/signing/v1");
        using var encryption = KeyDerivation.Derive(seed.Span, "hinkelstein/person/encryption/v1");
        this.Signing = HybridSigningKey.FromSeed(signing.Span);
        this.Encryption = HybridEncryptionKey.FromSeed(encryption.Span);
    }

    public HybridSigningKey Signing { get; }

    public HybridEncryptionKey Encryption { get; }

    public string Id => Fingerprint.Of(this.Signing.PublicKey.Span);

    public ReadOnlySpan<byte> Seed => this.seed.Span;

    public Certificate Certify(ReadOnlyMemory<byte> deviceKey) => Certificate.Issue(this.Signing, this.Encryption, deviceKey);

    public void Dispose()
    {
        this.Signing.Dispose();
        this.Encryption.Dispose();
        this.seed.Dispose();
    }
}
