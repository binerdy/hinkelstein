using System.Security.Cryptography;

namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

// The two ways CTAP2 protects PIN and secrets between app and key. YubiKeys before firmware 5.4 only know the first.
internal sealed class PinProtocol : IDisposable
{
    private const int BlockSize = 16;
    private const int ShortTagSize = 16;

    private readonly byte[] hmacKey;
    private readonly byte[] aesKey;

    public PinProtocol(int version, ECParameters keyOfSecurityKey)
    {
        this.Version = version;
        using var mine = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var theirs = ECDiffieHellman.Create(keyOfSecurityKey);
        this.PublicKey = mine.ExportParameters(includePrivateParameters: false);
        var shared = mine.DeriveRawSecretAgreement(theirs.PublicKey);
        if (version == 1)
        {
            this.hmacKey = this.aesKey = SHA256.HashData(shared);
        }
        else
        {
            var salt = new byte[SHA256.HashSizeInBytes];
            this.hmacKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, SHA256.HashSizeInBytes, salt, "CTAP2 HMAC key"u8.ToArray());
            this.aesKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, SHA256.HashSizeInBytes, salt, "CTAP2 AES key"u8.ToArray());
        }

        CryptographicOperations.ZeroMemory(shared);
    }

    public int Version { get; }

    public ECParameters PublicKey { get; }

    public byte[] Encrypt(ReadOnlySpan<byte> plaintext)
    {
        using var aes = Aes.Create();
        aes.Key = this.aesKey;
        var iv = this.Version == 1 ? new byte[BlockSize] : RandomNumberGenerator.GetBytes(BlockSize);
        var ciphertext = aes.EncryptCbc(plaintext, iv, PaddingMode.None);
        return this.Version == 1 ? ciphertext : [.. iv, .. ciphertext];
    }

    public byte[] Decrypt(ReadOnlySpan<byte> ciphertext)
    {
        using var aes = Aes.Create();
        aes.Key = this.aesKey;
        return this.Version == 1
            ? aes.DecryptCbc(ciphertext, new byte[BlockSize], PaddingMode.None)
            : aes.DecryptCbc(ciphertext[BlockSize..], ciphertext[..BlockSize], PaddingMode.None);
    }

    public byte[] Authenticate(ReadOnlySpan<byte> message) => this.Authenticate(this.hmacKey, message);

    public byte[] Authenticate(ReadOnlySpan<byte> key, ReadOnlySpan<byte> message)
    {
        var tag = HMACSHA256.HashData(key, message);
        return this.Version == 1 ? tag[..ShortTagSize] : tag;
    }

    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(this.hmacKey);
        CryptographicOperations.ZeroMemory(this.aesKey);
    }
}
