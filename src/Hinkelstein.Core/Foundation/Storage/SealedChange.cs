using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace Hinkelstein.Core.Foundation.Storage;

// IsErased is this device's own note that it deleted the body. A body that is missing without it gets asked for again.
internal sealed record SealedChange(
    string Key,
    ReadOnlyMemory<byte> Digest,
    ReadOnlyMemory<byte>? Body,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IsErased = false)
{
    [JsonIgnore]
    public bool IsIntact => this.Key is not null
        && this.Digest.Length == SHA512.HashSizeInBytes
        && (this.Body is not { } body || this.Matches(body));

    [JsonIgnore]
    public bool IsGap => this.Body is null && !this.IsErased;

    public static SealedChange Create(string key, byte[] body) => new(key, DigestOf(key, body), body);

    public bool Matches(ReadOnlyMemory<byte> body) => CryptographicOperations.FixedTimeEquals(DigestOf(this.Key, body), this.Digest.Span);

    public SealedChange Erase() => this with { Body = null, IsErased = true };

    private static byte[] DigestOf(string key, ReadOnlyMemory<byte> body)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);
        hash.AppendData(SHA512.HashData(Encoding.UTF8.GetBytes(key)));
        hash.AppendData(body.Span);
        return hash.GetHashAndReset();
    }
}
