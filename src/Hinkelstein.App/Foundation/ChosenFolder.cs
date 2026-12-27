using Avalonia.Platform.Storage;
using Hinkelstein.Core.Backups;

namespace Hinkelstein.App.Foundation;

// A folder the user picked, which on phones is not an ordinary path.
internal sealed class ChosenFolder(IStorageFolder folder) : IBackupFolder
{
    public async Task<IReadOnlyList<BackupFile>> ListAsync(CancellationToken cancellation)
    {
        var files = new List<BackupFile>();
        await foreach (var item in folder.GetItemsAsync().WithCancellation(cancellation))
        {
            using (item)
            {
                var properties = await item.GetBasicPropertiesAsync();
                files.Add(new BackupFile(item.Name, properties.DateModified ?? DateTimeOffset.MinValue));
            }
        }

        return files;
    }

    public async Task<Stream> CreateAsync(string name, CancellationToken cancellation)
    {
        using var file = await folder.CreateFileAsync(name) ?? throw new IOException(name);
        return await file.OpenWriteAsync();
    }

    public async Task<Stream> OpenAsync(string name, CancellationToken cancellation)
    {
        using var file = await this.FindAsync(name);
        return await file.OpenReadAsync();
    }

    public async Task DeleteAsync(string name, CancellationToken cancellation)
    {
        using var file = await this.FindAsync(name);
        await file.DeleteAsync();
    }

    private async Task<IStorageFile> FindAsync(string name) => await folder.GetFileAsync(name) ?? throw new FileNotFoundException(null, name);
}
