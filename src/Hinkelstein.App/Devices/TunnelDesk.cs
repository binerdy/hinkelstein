using System.Security.Cryptography;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.App.Updating;
using Hinkelstein.Core.Foundation.Tunnels;

namespace Hinkelstein.App.Devices;

// Gets Cloudflare's program onto this computer and keeps it new, but only when the user says so.
public sealed partial class TunnelDesk(Workspace workspace, HttpClient http) : ObservableObject
{
    private const string Publisher = "Cloudflare, Inc.";

    private readonly TunnelProgram program = new(Path.Combine(workspace.Platform.DataFolder, "tools"), file => workspace.Platform.IsFrom(Publisher, file));
    private bool isLooking;

    public static bool IsPossibleHere => TunnelRelease.BuiltIn is not null;

    public HttpClient Http => http;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNews), nameof(Status), nameof(NextStep))]
    public partial string? Installed { get; private set; }

    public bool HasNews => this.Installed is not null && workspace.Settings.Current.NewestTunnel is { } newest && Version.Parse(newest) > Version.Parse(this.Installed);

    public string Offer => Texts.Format("tunnel.offer", workspace.Settings.Current.NewestTunnel ?? string.Empty);

    public string Status => this.Installed is null ? Texts.Get("tunnel.missing") : Texts.Format("tunnel.installed", this.Installed);

    public string NextStep => (this.Installed, this.HasNews) switch
    {
        (null, _) => Texts.Format("tunnel.install", TunnelRelease.BuiltIn?.Megabytes ?? 0),
        (_, true) => Texts.Format("update.offer", workspace.Settings.Current.NewestTunnel ?? string.Empty),
        _ => Texts.Get("update.check"),
    };

    public static async Task<bool> TryAsync(Func<Task> open)
    {
        try
        {
            await open();
            return true;
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or TimeoutException or OperationCanceledException or UnauthorizedAccessException
            or CryptographicException or JsonException or System.ComponentModel.Win32Exception or ObjectDisposedException)
        {
            return false;
        }
    }

    // Null if the program is not here yet.
    public async Task<TunnelProgram?> FindAsync(CancellationToken cancellation)
    {
        TunnelRelease? found = null;
        await TryAsync(async () => found = IsPossibleHere ? await this.program.FindInstalledAsync(cancellation) : null);
        this.Installed = found?.Version;
        return found is null ? null : this.program;
    }

    // Null if this computer has to do without a tunnel.
    public async Task<TunnelProgram?> PrepareAsync(CancellationToken cancellation)
    {
        if (await this.FindAsync(cancellation) is { } found)
        {
            return found;
        }

        if (TunnelRelease.BuiltIn is not { } builtIn)
        {
            return null;
        }

        var question = new Question
        {
            Title = Texts.Get("tunnel.fetch"),
            Message = $"{Texts.Get("tunnel.fetchHelp")} {Texts.Get("tunnel.help")}",
            Accept = Texts.Format("tunnel.fetchYes", builtIn.Megabytes),
            Refuse = Texts.Get("tunnel.fetchNo"),
        };
        if (await workspace.Dialogs.AskAsync(question, cancellation))
        {
            await this.InstallAsync();
        }

        return this.Installed is null ? null : this.program;
    }

    [RelayCommand]
    public Task InstallAsync() => workspace.Activity.RunAsync("busy.tunnel", async cancellation =>
    {
        await this.FindAsync(cancellation);
        var newest = await this.FindNewestAsync(cancellation);
        if (this.Installed is { } installed && !newest.IsNewerThan(installed))
        {
            workspace.Activity.Tell(Texts.Get("tunnel.none"));
            return;
        }

        await this.program.InstallAsync(newest, http, cancellation);
        this.Installed = newest.Version;
        workspace.Activity.Tell(Texts.Format("tunnel.installed", newest.Version));
    });

    public async Task LookIfDueAsync()
    {
        var settings = workspace.Settings.Current;
        if (this.isLooking || !settings.LooksForUpdates || !Daily.IsDue(settings.LookedForTunnelAt, workspace.Place.Time.GetUtcNow()))
        {
            return;
        }

        this.isLooking = true;
        await TryAsync(async () =>
        {
            if (await this.FindAsync(CancellationToken.None) is not null)
            {
                this.Note(await TunnelReleases.FindNewestAsync(http, CancellationToken.None));
            }
        });
        this.isLooking = false;
    }

    // Without GitHub's list, a first installation can still use the version Hinkelstein knows.
    private async Task<TunnelRelease> FindNewestAsync(CancellationToken cancellation)
    {
        var builtIn = TunnelRelease.BuiltIn!;
        try
        {
            var newest = await TunnelReleases.FindNewestAsync(http, cancellation);
            this.Note(newest);
            return newest?.IsNewerThan(builtIn.Version) == true ? newest : builtIn;
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException && this.Installed is null)
        {
            return builtIn;
        }
    }

    private void Note(TunnelRelease? newest)
    {
        workspace.Settings.Change(settings => settings with { NewestTunnel = newest?.Version, LookedForTunnelAt = workspace.Place.Time.GetUtcNow() });
        this.OnPropertyChanged(nameof(this.HasNews));
        this.OnPropertyChanged(nameof(this.Offer));
        this.OnPropertyChanged(nameof(this.NextStep));
    }
}
