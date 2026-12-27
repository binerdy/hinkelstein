using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Kems;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math.EC.Rfc7748;
using Org.BouncyCastle.Security;

namespace Hinkelstein.Core.Foundation.Cryptography;

internal sealed class HybridEncryptionKey : IDisposable
{
    public const int PublicKeySize = X25519.PointSize + MLKemPublicKeySize;
    public const int CiphertextSize = X25519.PointSize + MLKemCiphertextSize;

    private const int MLKemPublicKeySize = 1568;
    private const int MLKemCiphertextSize = 1568;
    private const int MLKemSeedSize = 64;

    private readonly SecretBytes material;
    private readonly MLKemPrivateKeyParameters mlKem;

    private HybridEncryptionKey(SecretBytes material)
    {
        this.material = material;
        this.mlKem = MLKemPrivateKeyParameters.FromSeed(MLKemParameters.ml_kem_1024, material.Span[X25519.ScalarSize..].ToArray());

        var publicKey = new byte[PublicKeySize];
        X25519.ScalarMultBase(material.Span[..X25519.ScalarSize], publicKey);
        this.mlKem.GetPublicKeyEncoded().CopyTo(publicKey, X25519.PointSize);
        this.PublicKey = publicKey;
    }

    public ReadOnlyMemory<byte> PublicKey { get; }

    public static HybridEncryptionKey FromSeed(ReadOnlySpan<byte> seed) =>
        new(KeyDerivation.Derive(seed, "hinkelstein/hybrid-encryption-key/v1", X25519.ScalarSize + MLKemSeedSize));

    public static HybridEncryptionKey Random()
    {
        using var seed = SecretBytes.Random(KeyDerivation.KeySize);
        return FromSeed(seed.Span);
    }

    public static byte[] Seal(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> plaintext, string context)
    {
        var (ciphertext, shared) = Encapsulate(publicKey);
        using (shared)
        {
            return [.. ciphertext, .. SealedBox.Seal(shared.Span, plaintext, context)];
        }
    }

    public static (byte[] Ciphertext, SecretBytes Shared) Encapsulate(ReadOnlySpan<byte> publicKey)
    {
        if (publicKey.Length != PublicKeySize)
        {
            throw new CryptographicException("This is not a hybrid public key.");
        }

        var ciphertext = new byte[CiphertextSize];
        var shared = new byte[KeyDerivation.KeySize * 2];

        using var ephemeral = SecretBytes.Random(X25519.ScalarSize);
        X25519.ScalarMultBase(ephemeral.Span, ciphertext);
        Agree(ephemeral.Span, publicKey[..X25519.PointSize], shared.AsSpan(KeyDerivation.KeySize));

        var encapsulator = new MLKemEncapsulator(MLKemParameters.ml_kem_1024);
        encapsulator.Init(new ParametersWithRandom(
            MLKemPublicKeyParameters.FromEncoding(MLKemParameters.ml_kem_1024, publicKey[X25519.PointSize..].ToArray()),
            new SecureRandom()));
        encapsulator.Encapsulate(ciphertext.AsSpan(X25519.PointSize), shared.AsSpan(0, KeyDerivation.KeySize));

        return (ciphertext, Combine(shared, ciphertext, publicKey));
    }

    public SecretBytes Open(ReadOnlySpan<byte> box, string context)
    {
        if (box.Length < CiphertextSize)
        {
            throw new CryptographicException("The box is too short.");
        }

        using var shared = this.Decapsulate(box[..CiphertextSize]);
        return SealedBox.Open(shared.Span, box[CiphertextSize..], context);
    }

    public SecretBytes Decapsulate(ReadOnlySpan<byte> ciphertext)
    {
        if (ciphertext.Length != CiphertextSize)
        {
            throw new CryptographicException("This is not a hybrid ciphertext.");
        }

        var shared = new byte[KeyDerivation.KeySize * 2];
        Agree(this.material.Span[..X25519.ScalarSize], ciphertext[..X25519.PointSize], shared.AsSpan(KeyDerivation.KeySize));

        var decapsulator = new MLKemDecapsulator(MLKemParameters.ml_kem_1024);
        decapsulator.Init(this.mlKem);
        decapsulator.Decapsulate(ciphertext[X25519.PointSize..], shared.AsSpan(0, KeyDerivation.KeySize));

        return Combine(shared, ciphertext, this.PublicKey.Span);
    }

    public void Dispose() => this.material.Dispose();

    private static void Agree(ReadOnlySpan<byte> privateKey, ReadOnlySpan<byte> publicKey, Span<byte> shared)
    {
        if (!X25519.CalculateAgreement(privateKey, publicKey, shared))
        {
            throw new CryptographicException("The X25519 public key is invalid.");
        }
    }

    private static SecretBytes Combine(byte[] shared, ReadOnlySpan<byte> ciphertext, ReadOnlySpan<byte> publicKey)
    {
        using var transcript = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);
        transcript.AppendData(Encoding.UTF8.GetBytes("hinkelstein/hybrid-kem/v1"));
        transcript.AppendData(ciphertext);
        transcript.AppendData(publicKey);

        using var secret = SecretBytes.TakeOver(shared);
        return KeyDerivation.Derive(secret.Span, "hinkelstein/hybrid-kem/v1", KeyDerivation.KeySize, transcript.GetHashAndReset());
    }
}
