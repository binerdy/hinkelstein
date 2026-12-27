using System.Security.Cryptography;
using System.Text.Json;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Keys;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Backups;

// An export holds only the chosen databases and opens with the same YubiKeys. There is no readable export.
public static class Exporter
{
    public static async Task ExportAsync(
        OpenVault vault, IReadOnlyList<string> databases, Stream target, Confirmation confirmation, CancellationToken cancellation)
    {
        confirmation.Use();
        var session = vault.Session;
        var chosen = databases.Select(session.FindDatabase).OfType<Passwords.Database>().ToList();
        IReadOnlyList<ExportedDatabase> exported =
            [.. chosen.Select(database => new ExportedDatabase(database.Id, database.Owner, database.Records.Keys.Export()))];

        using var keys = KeyChain.Create(session.Place.Time);
        var source = session.Vault.Lock;
        var vaultLock = VaultLock.Create(source.Vault, source.Salt, source.Slots, keys, session.Person);
        var plaintext = JsonSerializer.SerializeToUtf8Bytes(exported, BackupsJson.Default.IReadOnlyListExportedDatabase);
        var sealedKeys = SealedBox.Seal(keys.Current.Span, plaintext, ContextOf(source.Vault));
        CryptographicOperations.ZeroMemory(plaintext);

        IEnumerable<(string, byte[])> files =
        [
            (Archive.LockName, JsonSerializer.SerializeToUtf8Bytes(vaultLock, BackupsJson.Default.VaultLock)),
            (Archive.KeysName, sealedKeys),
            .. chosen.SelectMany(database => session.Vault.ReadFilesOf(database.Id)),
        ];
        await Archive.WriteAsync(target, source.Vault, session.Place.Time.GetUtcNow(), files, cancellation).ConfigureAwait(false);
    }

    internal static string ContextOf(string vault) => $"export|{vault}";
}
