namespace Hinkelstein.Core.Backups;

public sealed class BackupDirectory(string path) : IBackupFolder
{
    public Task<IReadOnlyList<BackupFile>> ListAsync(CancellationToken cancellation) =>
        Task.FromResult<IReadOnlyList<BackupFile>>(Directory.Exists(path)
            ? [.. new DirectoryInfo(path).EnumerateFiles("*" + Archive.Extension).Select(file => new BackupFile(file.Name, file.LastWriteTimeUtc))]
            : []);

    public Task<Stream> CreateAsync(string name, CancellationToken cancellation)
    {
        Directory.CreateDirectory(path);
        return Task.FromResult<Stream>(File.Create(this.PathOf(name)));
    }

    public Task<Stream> OpenAsync(string name, CancellationToken cancellation) => Task.FromResult<Stream>(File.OpenRead(this.PathOf(name)));

    public Task DeleteAsync(string name, CancellationToken cancellation)
    {
        File.Delete(this.PathOf(name));
        return Task.CompletedTask;
    }

    private string PathOf(string name) => Path.Combine(path, Path.GetFileName(name));
}
