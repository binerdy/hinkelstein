using System.Globalization;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Backups;

// Writes backups on its own. The vault may stay locked, because everything is copied as it lies on the disk.
public sealed class BackupKeeper(Vault vault, IBackupFolder folder)
{
    public const int KeptBackups = 10;
    public static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    private string Prefix => $"hinkelstein-backup-{Fingerprint.Shorten(vault.Id.ToUpperInvariant())}-";

    public async Task<DateTimeOffset?> LastBackupAsync(CancellationToken cancellation) =>
        (await this.OwnBackupsAsync(cancellation).ConfigureAwait(false)).Max(backup => (DateTimeOffset?)backup.WrittenAt);

    public async Task<bool> BackUpIfDueAsync(CancellationToken cancellation)
    {
        var last = await this.LastBackupAsync(cancellation).ConfigureAwait(false);
        var isDue = last is null || (vault.Place.Time.GetUtcNow() - last >= Interval && vault.ChangedAt > last);
        if (isDue)
        {
            await this.BackUpAsync(cancellation).ConfigureAwait(false);
        }

        return isDue;
    }

    public async Task BackUpAsync(CancellationToken cancellation)
    {
        var now = vault.Place.Time.GetUtcNow();
        var name = this.Prefix + now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture) + Archive.Extension;
        await using (var target = await folder.CreateAsync(name, cancellation).ConfigureAwait(false))
        {
            await Archive.WriteAsync(target, vault.Id, now, vault.ReadAllFiles(), cancellation).ConfigureAwait(false);
        }

        await this.VerifyAsync(name, cancellation).ConfigureAwait(false);
        await this.DeleteOldBackupsAsync(cancellation).ConfigureAwait(false);
    }

    private async Task VerifyAsync(string name, CancellationToken cancellation)
    {
        await using var written = await folder.OpenAsync(name, cancellation).ConfigureAwait(false);
        await Archive.ReadAsync(written, cancellation).ConfigureAwait(false);
    }

    private async Task DeleteOldBackupsAsync(CancellationToken cancellation)
    {
        var backups = await this.OwnBackupsAsync(cancellation).ConfigureAwait(false);
        foreach (var old in backups.OrderByDescending(backup => backup.Name, StringComparer.Ordinal).Skip(KeptBackups))
        {
            await folder.DeleteAsync(old.Name, cancellation).ConfigureAwait(false);
        }
    }

    private async Task<IReadOnlyList<BackupFile>> OwnBackupsAsync(CancellationToken cancellation) =>
        [.. (await folder.ListAsync(cancellation).ConfigureAwait(false)).Where(backup => backup.Name.StartsWith(this.Prefix, StringComparison.Ordinal))];
}
