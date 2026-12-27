using Avalonia.Platform.Storage;
using Hinkelstein.Core.Backups;

namespace Hinkelstein.App.Foundation;

public sealed class Files(Func<IStorageProvider?> storage)
{
    private const long LargestFile = 200L * 1024 * 1024;

    // Choosing a file leaves the app for a moment, which must not lock the vault.
    public bool IsPicking { get; private set; }

    public async Task<PickedFile?> OpenAsync(string title)
    {
        var picked = await this.PickAsync(async provider => await provider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title }));
        if (picked is not [var file])
        {
            return null;
        }

        using (file)
        {
            await using var source = await file.OpenReadAsync();
            using var content = new MemoryStream();
            await source.CopyToAsync(content);
            return content.Length <= LargestFile ? new PickedFile(file.Name, content.ToArray()) : throw new IOException(file.Name);
        }
    }

    public async Task<bool> SaveAsync(string title, string name, Func<Stream, Task> write)
    {
        var file = await this.PickAsync(provider => provider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = title, SuggestedFileName = name }));
        if (file is null)
        {
            return false;
        }

        using (file)
        {
            await using var target = await file.OpenWriteAsync();
            await write(target);
            return true;
        }
    }

    public async Task<(string Bookmark, string Name)?> ChooseFolderAsync(string title)
    {
        var picked = await this.PickAsync(async provider => await provider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title }));
        if (picked is not [var folder])
        {
            return null;
        }

        using (folder)
        {
            return await folder.SaveBookmarkAsync() is { } bookmark ? (bookmark, folder.TryGetLocalPath() ?? folder.Name) : null;
        }
    }

    public async Task<IBackupFolder?> OpenFolderAsync(string bookmark) =>
        storage() is { } provider && await provider.OpenFolderBookmarkAsync(bookmark) is { } folder ? new ChosenFolder(folder) : null;

    private async Task<T?> PickAsync<T>(Func<IStorageProvider, Task<T?>> pick)
        where T : class
    {
        this.IsPicking = true;
        try
        {
            return storage() is { } provider ? await pick(provider) : null;
        }
        finally
        {
            this.IsPicking = false;
        }
    }
}
