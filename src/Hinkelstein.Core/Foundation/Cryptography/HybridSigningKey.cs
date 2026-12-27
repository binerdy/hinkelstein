using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Math.EC.Rfc8032;

namespace Hinkelstein.Core.Foundation.Cryptography;

internal sealed class HybridSigningKey : IDisposable
{
    public const int PublicKeySize = Ed25519PublicKeySize + MLDsaPublicKeySize;
    public const int SignatureSize = Ed25519SignatureSize + MLDsaSignatureSize;

    private const int Ed25519PublicKeySize = 32;
    private const int Ed25519SignatureSize = 64;
    private const int Ed25519SeedSize = 32;
    private const int MLDsaPublicKeySize = 1952;
    private const int MLDsaSignatureSize = 3309;
    private const int MLDsaSeedSize = 32;

    private readonly SecretBytes material;
    private readonly MLDsaPrivateKeyParameters mlDsa;

    private HybridSigningKey(SecretBytes material)
    {
        this.material = material;
        this.mlDsa = MLDsaPrivateKeyParameters.FromSeed(MLDsaParameters.ml_dsa_65, material.Span[Ed25519SeedSize..].ToArray());

        var publicKey = new byte[PublicKeySize];
        Ed25519.GeneratePublicKey(material.Span[..Ed25519SeedSize], publicKey);
        this.mlDsa.GetPublicKeyEncoded().CopyTo(publicKey, Ed25519PublicKeySize);
        this.PublicKey = publicKey;
    }

    public ReadOnlyMemory<byte> PublicKey { get; }

    public static HybridSigningKey FromSeed(ReadOnlySpan<byte> seed) =>
        new(KeyDerivation.Derive(seed, "hinkelstein/hybrid-signing-key/v1", Ed25519SeedSize + MLDsaSeedSize));

    public static bool Verify(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> message, ReadOnlySpan<byte> signature, string context)
    {
        if (publicKey.Length != PublicKeySize || signature.Length != SignatureSize)
        {
            return false;
        }

        var framed = Frame(message, context);
        var classic = Ed25519.Verify(
            signature[..Ed25519SignatureSize].ToArray(), 0, publicKey[..Ed25519PublicKeySize].ToArray(), 0, framed, 0, framed.Length);

        var verifier = new MLDsaSigner(MLDsaParameters.ml_dsa_65, deterministic: true);
        verifier.Init(
            forSigning: false,
            MLDsaPublicKeyParameters.FromEncoding(MLDsaParameters.ml_dsa_65, publicKey[Ed25519PublicKeySize..].ToArray()));
        verifier.BlockUpdate(framed);
        return verifier.VerifySignature(signature[Ed25519SignatureSize..].ToArray()) && classic;
    }

    public byte[] Sign(ReadOnlySpan<byte> message, string context)
    {
        var framed = Frame(message, context);
        var classic = new byte[Ed25519SignatureSize];
        Ed25519.Sign(this.material.Span[..Ed25519SeedSize].ToArray(), 0, framed, 0, framed.Length, classic, 0);

        var signer = new MLDsaSigner(MLDsaParameters.ml_dsa_65, deterministic: true);
        signer.Init(forSigning: true, this.mlDsa);
        signer.BlockUpdate(framed);
        return [.. classic, .. signer.GenerateSignature()];
    }

    public void Dispose() => this.material.Dispose();

    private static byte[] Frame(ReadOnlySpan<byte> message, string context) =>
        [.. "hinkelstein/signature/v1\0"u8, .. SHA256.HashData(Encoding.UTF8.GetBytes(context)), .. message];
}
