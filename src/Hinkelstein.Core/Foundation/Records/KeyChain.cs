using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.Records;

internal sealed class KeyChain : IDisposable
{
    private readonly SortedDictionary<string, SecretBytes> keys = new(StringComparer.Ordinal);

    public string CurrentId => this.keys.Keys.Last();

    public SecretBytes Current => this.keys[this.CurrentId];

    public SecretBytes this[string id] =>
        this.keys.GetValueOrDefault(id) ?? throw new CryptographicException("This was encrypted with a key we do not have.");

    public static KeyChain Create(TimeProvider time)
    {
        var chain = new KeyChain();
        chain.Rotate(time);
        return chain;
    }

    public static KeyChain From(IReadOnlyDictionary<string, byte[]> exported)
    {
        var chain = new KeyChain();
        chain.Add(exported);
        return chain;
    }

    public bool Has(string id) => this.keys.ContainsKey(id);

    public void Add(IReadOnlyDictionary<string, byte[]> exported)
    {
        foreach (var (id, key) in exported)
        {
            if (!this.keys.ContainsKey(id))
            {
                this.keys[id] = SecretBytes.CopyOf(key);
            }
        }
    }

    // Ids start with the time, so the newest key sorts last on every device.
    public string Rotate(TimeProvider time)
    {
        var id = $"{time.GetUtcNow().Ticks:D19}-{Fingerprint.Encode(RandomNumberGenerator.GetBytes(5))}";
        this.keys[id] = SecretBytes.Random(KeyDerivation.KeySize);
        return id;
    }

    public Dictionary<string, byte[]> Export() => this.keys.ToDictionary(pair => pair.Key, pair => pair.Value.Span.ToArray());

    public void Dispose()
    {
        foreach (var key in this.keys.Values)
        {
            key.Dispose();
        }
    }
}
