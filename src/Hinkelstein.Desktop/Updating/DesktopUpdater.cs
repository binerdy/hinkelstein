using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Updates;
using Velopack;
using Velopack.Sources;

namespace Hinkelstein.Desktop.Updating;

// Velopack only ever sees files whose signatures have been checked before.
internal sealed class DesktopUpdater : IUpdater
{
    private static readonly HttpClient Http = CreateClient();

    private readonly UpdateFinder finder = new(Http, ReleaseSource.Address, ReleaseSource.Signers);
    private readonly string folder = Path.Combine(DesktopFolders.Data, "updates");
    private (UpdateManager Manager, VelopackAsset Asset)? ready;

    public bool CanUpdate => this.finder.CanUpdate && new UpdateManager(new SimpleFileSource(new DirectoryInfo(DesktopFolders.Data))).IsInstalled;

    private static string Channel => true switch
    {
        _ when OperatingSystem.IsWindows() => "win",
        _ when OperatingSystem.IsMacOS() => "osx",
        _ => "linux",
    };

    public async Task<string?> PrepareAsync(CancellationToken cancellation)
    {
        if (await this.finder.FindNewerAsync(AppVersion.Installed, cancellation) is not { } release)
        {
            return null;
        }

        if (Directory.Exists(this.folder))
        {
            Directory.Delete(this.folder, recursive: true);
        }

        var needed = release.Files.Where(file => file.Name == $"releases.{Channel}.json" || file.Name.EndsWith($"-{Channel}-full.nupkg", StringComparison.Ordinal));
        foreach (var file in needed)
        {
            await this.finder.DownloadAsync(release, file.Name, this.folder, cancellation);
        }

        var manager = new UpdateManager(new SimpleFileSource(new DirectoryInfo(this.folder)));
        if (await manager.CheckForUpdatesAsync() is not { } update)
        {
            return null;
        }

        await manager.DownloadUpdatesAsync(update, cancelToken: cancellation);
        this.ready = (manager, update.TargetFullRelease);
        return release.Version;
    }

    public void InstallAndRestart()
    {
        if (this.ready is var (manager, asset))
        {
            manager.ApplyUpdatesAndRestart(asset);
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Hinkelstein");
        return client;
    }
}
