using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.Records;

internal sealed partial class KeyChain : IDisposable
{
    private const int TimeDigits = 19;

    private readonly SortedDictionary<string, SecretBytes> keys = [with(StringComparer.Ordinal)];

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

    public static bool IsWellFormed(IReadOnlyDictionary<string, byte[]>? exported) =>
        exported?.All(pair => KeyId().IsMatch(pair.Key) && pair.Value?.Length == KeyDerivation.KeySize) == true;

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

    // Ids start with the time, so the newest key sorts last on every device, also if the clock of this one is behind.
    public string Rotate(TimeProvider time)
    {
        var newest = this.keys.Count == 0 ? 0 : long.Parse(this.CurrentId.AsSpan(0, TimeDigits), CultureInfo.InvariantCulture);
        var id = $"{Math.Max(time.GetUtcNow().Ticks, newest + 1):D19}-{Fingerprint.Encode(RandomNumberGenerator.GetBytes(5))}";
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

        // An erased key is all zeros, and nothing may ever be encrypted with that.
        this.keys.Clear();
    }

    [GeneratedRegex("^[0-9]{19}-[0-9A-Z]{1,20}$")]
    private static partial Regex KeyId();
}
