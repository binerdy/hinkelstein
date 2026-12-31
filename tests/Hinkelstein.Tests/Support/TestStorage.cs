using System.Reflection;
using Avalonia.Platform.Storage;

namespace Hinkelstein.Tests.Support;

// Avalonia lets nobody else implement its file dialogs, so this one answers for a folder on the disk.
public class TestStorage : DispatchProxy
{
    private string path = string.Empty;
    private List<string?> starts = [];

    public static (IStorageProvider Provider, IReadOnlyList<string?> Starts) Create(string folder)
    {
        var provider = Create<IStorageProvider, TestStorage>();
        var storage = (TestStorage)(object)provider;
        storage.path = folder;
        return (provider, storage.starts);
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
    {
        nameof(IDisposable.Dispose) => null,
        "get_Name" => Path.GetFileName(this.path),
        "get_Path" => new Uri(this.path, UriKind.Absolute),
        nameof(IStorageProvider.OpenFolderBookmarkAsync) => Task.FromResult<IStorageBookmarkFolder?>(Directory.Exists((string)args![0]!) ? this.Folder((string)args[0]!) : null),
        nameof(IStorageProvider.TryGetFolderFromPathAsync) => Task.FromResult<IStorageFolder?>(null),
        nameof(IStorageProvider.OpenFolderPickerAsync) => Task.FromResult<IReadOnlyList<IStorageFolder>>([this.Folder(this.path)]),
        nameof(IStorageProvider.SaveFilePickerAsync) => Task.FromResult<IStorageFile?>(this.Save((FilePickerSaveOptions)args![0]!)),
        nameof(IStorageProvider.OpenFilePickerAsync) => Task.FromResult<IReadOnlyList<IStorageFile>>(this.Open((FilePickerOpenOptions)args![0]!)),
        nameof(IStorageItem.SaveBookmarkAsync) => Task.FromResult<string?>(this.path),
        nameof(IStorageItem.GetBasicPropertiesAsync) => Task.FromResult(new StorageItemProperties(null, null, System.IO.File.GetLastWriteTimeUtc(this.path))),
        nameof(IStorageFolder.GetItemsAsync) => Directory.GetFiles(this.path).Select(file => (IStorageItem)this.File(file)).ToAsyncEnumerable(),
        nameof(IStorageFolder.CreateFileAsync) or nameof(IStorageFolder.GetFileAsync) => Task.FromResult<IStorageFile?>(this.File(Path.Combine(this.path, (string)args![0]!))),
        nameof(IStorageFile.OpenWriteAsync) => Task.FromResult<Stream>(System.IO.File.Create(this.path)),
        nameof(IStorageFile.OpenReadAsync) => Task.FromResult<Stream>(System.IO.File.OpenRead(this.path)),
        _ => throw new NotSupportedException(targetMethod?.Name),
    };

    private IStorageBookmarkFolder Folder(string folder) => this.At<IStorageBookmarkFolder>(folder);

    private IStorageFile File(string file) => this.At<IStorageFile>(file);

    private IStorageFile Save(FilePickerSaveOptions options)
    {
        this.starts.Add(options.SuggestedStartLocation?.Name);
        return this.File(Path.Combine(this.path, options.SuggestedFileName!));
    }

    private IReadOnlyList<IStorageFile> Open(FilePickerOpenOptions options)
    {
        this.starts.Add(options.SuggestedStartLocation?.Name);
        return [this.File(Directory.GetFiles(this.path).Single())];
    }

    private T At<T>(string place)
        where T : class
    {
        var item = Create<T, TestStorage>();
        var storage = (TestStorage)(object)item;
        storage.path = place;
        storage.starts = this.starts;
        return item;
    }
}
