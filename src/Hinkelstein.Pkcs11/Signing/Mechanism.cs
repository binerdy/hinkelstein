using Hinkelstein.Core.Shell.Signing;

namespace Hinkelstein.Pkcs11.Signing;

// Without a hash, the program has hashed already.
internal sealed record Mechanism(uint Id, SignatureScheme Scheme, HashKind? Hash)
{
    public static IReadOnlyList<Mechanism> All { get; } =
    [
        new(0x0001, SignatureScheme.RsaPkcs1, null),
        new(0x0040, SignatureScheme.RsaPkcs1, HashKind.Sha256),
        new(0x0041, SignatureScheme.RsaPkcs1, HashKind.Sha384),
        new(0x0042, SignatureScheme.RsaPkcs1, HashKind.Sha512),
        new(0x000D, SignatureScheme.RsaPss, null),
        new(0x0043, SignatureScheme.RsaPss, HashKind.Sha256),
        new(0x0044, SignatureScheme.RsaPss, HashKind.Sha384),
        new(0x0045, SignatureScheme.RsaPss, HashKind.Sha512),
        new(0x1041, SignatureScheme.Ecdsa, null),
        new(0x1044, SignatureScheme.Ecdsa, HashKind.Sha256),
        new(0x1045, SignatureScheme.Ecdsa, HashKind.Sha384),
        new(0x1046, SignatureScheme.Ecdsa, HashKind.Sha512),
        new(0x1057, SignatureScheme.Ed25519, null),
    ];

    public (uint Smallest, uint Largest) KeyBits => this.Scheme switch
    {
        SignatureScheme.Ecdsa => (256, 521),
        SignatureScheme.Ed25519 => (255, 255),
        _ => (2048, 16384),
    };
}
