using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Foundation.Storage;

internal sealed record SealedChange(string Key, ReadOnlyMemory<byte> Digest, ReadOnlyMemory<byte>? Body)
{
    [JsonIgnore]
    public bool IsIntact => this.Body is not { } body || CryptographicOperations.FixedTimeEquals(DigestOf(this.Key, body), this.Digest.Span);

    public static SealedChange Create(string key, byte[] body) => new(key, DigestOf(key, body), body);

    public SealedChange WithoutBody() => this with { Body = null };

    private static byte[] DigestOf(string key, ReadOnlyMemory<byte> body)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);
        hash.AppendData(SHA512.HashData(Encoding.UTF8.GetBytes(key)));
        hash.AppendData(body.Span);
        return hash.GetHashAndReset();
    }
}
