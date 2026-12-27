namespace Hinkelstein.Core.Backups;

public interface IBackupFolder
{
    Task<IReadOnlyList<BackupFile>> ListAsync(CancellationToken cancellation);

    Task<Stream> CreateAsync(string name, CancellationToken cancellation);

    Task<Stream> OpenAsync(string name, CancellationToken cancellation);

    Task DeleteAsync(string name, CancellationToken cancellation);
}
