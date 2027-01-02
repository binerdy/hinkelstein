using System.Security.Cryptography;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Utilities;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;

namespace Hinkelstein.Core.Foundation.Cryptography;

// A user's own private key: RSA, a NIST curve or Ed25519, in any of the usual PEM formats.
internal sealed class PrivateKey
{
    private const int SmallestRsaKey = 2048;
    private const int NewRsaKey = 4096;

    private PrivateKey(AsymmetricKeyParameter key)
    {
        this.Key = key;
        this.PublicKey = key switch
        {
            RsaPrivateCrtKeyParameters rsa => new RsaKeyParameters(false, rsa.Modulus, rsa.PublicExponent),
            ECPrivateKeyParameters curve => new ECPublicKeyParameters(curve.AlgorithmName, curve.Parameters.G.Multiply(curve.D).Normalize(), curve.PublicKeyParamSet),
            Ed25519PrivateKeyParameters edwards => edwards.GeneratePublicKey(),
            _ => throw new CryptographicException("This kind of private key is not supported."),
        };
        if (this.PublicKey is RsaKeyParameters { Modulus.BitLength: < SmallestRsaKey })
        {
            throw new CryptographicException("RSA keys below 2048 bits are not safe.");
        }
    }

    public AsymmetricKeyParameter Key { get; }

    public AsymmetricKeyParameter PublicKey { get; }

    public int CurveBits => (this.Key as ECPrivateKeyParameters)?.Parameters.Curve.FieldSize ?? 0;

    public string CertificateAlgorithm => this.Key switch
    {
        RsaPrivateCrtKeyParameters => "SHA256withRSA",
        ECPrivateKeyParameters => "SHA256withECDSA",
        _ => "Ed25519",
    };

    public static PrivateKey From(AsymmetricKeyParameter key) => new(key);

    public static PrivateKey Read(string pem)
    {
        try
        {
            using var source = new StringReader(pem.Trim());
            using var reader = new PemReader(source);
            if (pem.Contains("BEGIN OPENSSH PRIVATE KEY", StringComparison.Ordinal))
            {
                return new PrivateKey(OpenSshPrivateKeyUtilities.ParsePrivateKeyBlob(reader.ReadPemObject().Content));
            }

            return reader.ReadObject() switch
            {
                AsymmetricCipherKeyPair pair => new PrivateKey(pair.Private),
                AsymmetricKeyParameter { IsPrivate: true } key => new PrivateKey(key),
                _ => throw new CryptographicException("There is no private key in this text."),
            };
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or InvalidCastException)
        {
            throw new CryptographicException("The private key cannot be read. If a password protects it, remove that first.", exception);
        }
    }

    public static AsymmetricKeyParameter ReadPublic(string pem)
    {
        if (!pem.Contains("BEGIN PUBLIC KEY", StringComparison.Ordinal))
        {
            return Read(pem).PublicKey;
        }

        try
        {
            using var source = new StringReader(pem.Trim());
            using var reader = new PemReader(source);
            return PublicKeyFactory.CreateKey(reader.ReadPemObject().Content);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or InvalidCastException)
        {
            throw new CryptographicException("The public key cannot be read.", exception);
        }
    }

    public static PrivateKey CreateEd25519() => new(new Ed25519PrivateKeyParameters(new SecureRandom()));

    public static PrivateKey CreateRsa()
    {
        var generator = new RsaKeyPairGenerator();
        generator.Init(new RsaKeyGenerationParameters(Org.BouncyCastle.Math.BigInteger.ValueOf(65537), new SecureRandom(), NewRsaKey, 128));
        return new PrivateKey(generator.GenerateKeyPair().Private);
    }

    public static PrivateKey CreateP256()
    {
        var generator = new ECKeyPairGenerator();
        generator.Init(new ECKeyGenerationParameters(Org.BouncyCastle.Asn1.Sec.SecObjectIdentifiers.SecP256r1, new SecureRandom()));
        return new PrivateKey(generator.GenerateKeyPair().Private);
    }

    public string PrintPrivate() =>
        PemEncoding.WriteString("PRIVATE KEY", PrivateKeyInfoFactory.CreatePrivateKeyInfo(this.Key).GetDerEncoded());

    public string PrintPublic() =>
        PemEncoding.WriteString("PUBLIC KEY", this.ExportPublic());

    public byte[] ExportPublic() => SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(this.PublicKey).GetDerEncoded();

    public byte[] Sign(string algorithm, ReadOnlySpan<byte> message)
    {
        var signer = SignerUtilities.GetSigner(algorithm);
        signer.Init(forSigning: true, this.Key);
        signer.BlockUpdate(message);
        return signer.GenerateSignature();
    }

    // ECDSA signatures come as r and s in fixed length, the way PKCS#11 wants them.
    public byte[] SignHash(ReadOnlySpan<byte> hash, HashAlgorithmName algorithm, bool isPss)
    {
        var encoded = PrivateKeyInfoFactory.CreatePrivateKeyInfo(this.Key).GetDerEncoded();
        try
        {
            if (this.Key is RsaPrivateCrtKeyParameters)
            {
                using var rsa = RSA.Create();
                rsa.ImportPkcs8PrivateKey(encoded, out _);
                return rsa.SignHash(hash.ToArray(), algorithm, isPss ? RSASignaturePadding.Pss : RSASignaturePadding.Pkcs1);
            }

            if (this.Key is ECPrivateKeyParameters)
            {
                using var curve = ECDsa.Create();
                curve.ImportPkcs8PrivateKey(encoded, out _);
                return curve.SignHash(hash.ToArray());
            }

            throw new CryptographicException("This kind of key signs whole messages, not hashes.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(encoded);
        }
    }
}
