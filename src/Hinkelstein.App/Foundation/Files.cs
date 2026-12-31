using Avalonia.Platform.Storage;
using Hinkelstein.Core.Backups;

namespace Hinkelstein.App.Foundation;

public sealed class Files(Func<IStorageProvider?> storage)
{
    private const long LargestFile = 200L * 1024 * 1024;

    // Choosing a file leaves the app for a moment, which must not lock the vault.
    public bool IsPicking { get; private set; }

    public async Task<PickedFile?> OpenAsync(string title, string? folder = null)
    {
        var picked = await this.PickAsync(async provider =>
        {
            using var start = await FindFolderAsync(provider, folder);
            return await provider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = title, SuggestedStartLocation = start });
        });
        if (picked is not [var file])
        {
            return null;
        }

        using (file)
        {
            await using var source = await file.OpenReadAsync();
            using var content = new MemoryStream();
            var buffer = new byte[81920];
            while (await source.ReadAsync(buffer) is var count and > 0)
            {
                await content.WriteAsync(buffer.AsMemory(0, count));
                if (content.Length > LargestFile)
                {
                    throw new IOException(Texts.Format("problem.tooLarge", file.Name));
                }
            }

            return new PickedFile(file.Name, content.ToArray());
        }
    }

    public async Task<bool> SaveAsync(string title, string name, Func<Stream, Task> write, string? folder = null)
    {
        var file = await this.PickAsync(async provider =>
        {
            using var start = await FindFolderAsync(provider, folder);
            return await provider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = title, SuggestedFileName = name, SuggestedStartLocation = start });
        });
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

    // Starts in a folder that file dialogs usually hide.
    public async Task<string?> ChooseLocalFolderAsync(string title, string? start)
    {
        var picked = await this.PickAsync(async provider =>
        {
            using var folder = start is null ? null : await provider.TryGetFolderFromPathAsync(start);
            return await provider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, SuggestedStartLocation = folder });
        });
        if (picked is not [var chosen])
        {
            return null;
        }

        using (chosen)
        {
            return chosen.TryGetLocalPath();
        }
    }

    public async Task<IBackupFolder?> OpenFolderAsync(string bookmark) =>
        storage() is { } provider && await provider.OpenFolderBookmarkAsync(bookmark) is { } folder ? new ChosenFolder(folder) : null;

    private static async Task<IStorageFolder?> FindFolderAsync(IStorageProvider provider, string? bookmark) =>
        bookmark is null ? null : await provider.OpenFolderBookmarkAsync(bookmark);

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
