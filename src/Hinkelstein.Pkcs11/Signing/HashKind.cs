using Org.BouncyCastle.Asn1.Nist;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;

namespace Hinkelstein.Pkcs11.Signing;

// Hashes that are still safe. Anything older is refused.
internal sealed record HashKind(string Name, int Length, uint Id, uint MaskGeneration, string ObjectId)
{
    public static readonly HashKind Sha256 = new("SHA256", 32, 0x250, 2, NistObjectIdentifiers.IdSha256.Id);
    public static readonly HashKind Sha384 = new("SHA384", 48, 0x260, 3, NistObjectIdentifiers.IdSha384.Id);
    public static readonly HashKind Sha512 = new("SHA512", 64, 0x270, 4, NistObjectIdentifiers.IdSha512.Id);

    private static readonly HashKind[] All = [Sha256, Sha384, Sha512];

    public static HashKind? OfLength(int length) => Array.Find(All, kind => kind.Length == length);

    public static HashKind? OfId(uint id) => Array.Find(All, kind => kind.Id == id);

    // With RSA, a program that hashes itself wraps the hash in a DigestInfo, which names the algorithm.
    public static (HashKind Kind, byte[] Hash)? Unwrap(byte[] digestInfo)
    {
        try
        {
            var info = DigestInfo.GetInstance(digestInfo);
            var hash = info.Digest.GetOctets();
            var kind = Array.Find(All, kind => kind.ObjectId == info.DigestAlgorithm.Algorithm.Id);
            return kind?.Length == hash.Length ? (kind, hash) : null;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or InvalidOperationException)
        {
            return null;
        }
    }

    public IDigest Create() => this.Length switch
    {
        32 => new Sha256Digest(),
        48 => new Sha384Digest(),
        _ => new Sha512Digest(),
    };
}
