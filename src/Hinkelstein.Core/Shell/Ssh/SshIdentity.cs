using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Ssh;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Shell.Ssh;

public sealed class SshIdentity
{
    private readonly SshKey key;

    private SshIdentity(Database database, Entry entry, SshKey key)
    {
        this.Database = database.Id;
        this.Entry = entry.Id;
        this.Title = entry.Title;
        this.key = key;
    }

    public string Database { get; }

    public string Entry { get; }

    public string Title { get; }

    internal ReadOnlyMemory<byte> PublicKey => this.key.PublicKey;

    public static IReadOnlyList<SshIdentity> AllIn(OpenVault vault) =>
        [.. vault.Databases.All.SelectMany(database => database.Entries
            .Where(entry => entry.Kind == EntryKind.KeyPair)
            .Select(entry => TryCreate(database, entry))
            .OfType<SshIdentity>())];

    internal byte[] Sign(ReadOnlySpan<byte> message, uint flags) => this.key.Sign(message, flags);

    private static SshIdentity? TryCreate(Database database, Entry entry)
    {
        try
        {
            return new SshIdentity(database, entry, new SshKey(PrivateKey.Read(entry.PrivateKey)));
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}
