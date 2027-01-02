using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Entries;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Foundation.Tunnels;
using Hinkelstein.Core.Syncing;
using Hinkelstein.Core.Syncing.Internet;

namespace Hinkelstein.App.Devices;

// One device shows a code, the other one scans it, and both stay in sync until the page is closed.
public sealed partial class SyncPage : Page, IDisposable
{
    private static readonly TimeSpan ConnectedTime = TimeSpan.FromSeconds(15);

    private readonly Workspace workspace;
    private readonly SyncHub hub;
    private readonly CancellationTokenSource leaving = new();
    private readonly CancellationToken left;
    private readonly Dictionary<string, DateTimeOffset> syncedAt = [];
    private SyncInvitation? invitation;
    private bool isUnreachable;

    public SyncPage(Workspace workspace, SyncHub hub)
    {
        this.workspace = workspace;
        this.hub = hub;
        this.left = this.leaving.Token;
        this.Conflicts = new ConflictList(workspace);
        this.Estimate = new OpeningEstimate(workspace.Place.Time);
        hub.Synced += this.NoteSync;
    }

    public override string Title => Texts.Get("sync.title");

    // The way to the other device takes a while, and nobody touches this one meanwhile.
    public override TimeSpan? Patience => TimeSpan.FromMinutes(20);

    public ConflictList Conflicts { get; }

    public OpeningEstimate Estimate { get; }

    public bool HasNews => this.workspace.HasNews;

    public bool CanScan => this.workspace.Platform.CanScanCodes;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCode))]
    public partial string Code { get; private set; } = string.Empty;

    public bool HasCode => this.Code.Length > 0;

    [ObservableProperty]
    public partial string Status { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Detail { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsConnected { get; private set; }

    [ObservableProperty]
    public partial bool IsOpening { get; private set; }

    // The code leads only through the own network, but a tunnel could still be opened.
    [ObservableProperty]
    public partial bool CanOpenTunnel { get; private set; }

    public bool CanChooseCode => !this.IsVisiting;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChooseCode))]
    private partial bool IsVisiting { get; set; }

    public Task StartAsync() => this.CanScan ? this.ScanAsync() : this.InviteAsync();

    public override void Refresh()
    {
        this.Conflicts.ShowAll();
        this.ShowState();
    }

    public override void NotePresence() => this.ShowState();

    public override void Leave() => this.Dispose();

    // Conflicts show passwords, and a way through the internet must not stay open forever.
    public override void Forget() => this.workspace.Navigator.Back();

    public void Dispose()
    {
        this.hub.Synced -= this.NoteSync;
        if (!this.left.IsCancellationRequested)
        {
            this.leaving.Cancel();
        }

        this.leaving.Dispose();
        this.Estimate.Stop();
        this.invitation?.Dispose();
    }

    [RelayCommand]
    private Task ShowNewsAsync() => this.workspace.WakeAsync(_ => Task.CompletedTask);

    [RelayCommand]
    private async Task InviteAsync()
    {
        this.IsOpening = true;
        this.Code = string.Empty;
        this.ShowState();
        var opening = this.invitation ??= new SyncInvitation(this.hub, this.workspace.Door!.Vault);
        var hasTunnel = await this.OpenTunnelAsync(opening);
        if (this.left.IsCancellationRequested || this.invitation != opening)
        {
            return;
        }

        this.IsOpening = false;
        this.CanOpenTunnel = !hasTunnel && TunnelDesk.IsPossibleHere;
        this.Code = opening.Code;
        this.ShowState();
    }

    [RelayCommand]
    private async Task CopyCodeAsync()
    {
        await this.workspace.Clipboard.CopyAsync(this.Code);
        this.workspace.Activity.Tell(Texts.Get("sync.copied"));
    }

    [RelayCommand]
    private async Task ScanAsync()
    {
        string? scanned = null;
        await this.workspace.Activity.RunAsync("busy.scan", async cancellation => scanned = await this.workspace.Platform.ScanCodeAsync(cancellation));
        if (scanned is not null)
        {
            this.Visit(scanned);
        }
    }

    [RelayCommand]
    private async Task EnterCodeAsync()
    {
        var question = new Question { Title = Texts.Get("link.enter"), Message = Texts.Get("sync.enterHelp"), InputLabel = Texts.Get("link.code") };
        if (await this.workspace.Dialogs.AskAsync(question, this.left))
        {
            this.Visit(question.Input);
        }
    }

    private async Task<bool> OpenTunnelAsync(SyncInvitation from)
    {
        TunnelProgram? program = null;
        if (!await TunnelDesk.TryAsync(async () => program = await this.workspace.Tunnels.PrepareAsync(this.left)) || program is null || this.left.IsCancellationRequested)
        {
            return false;
        }

        this.Estimate.Start();
        var isOpen = await TunnelDesk.TryAsync(() => from.OpenTunnelAsync(program, this.workspace.Tunnels.Http, this.left));
        this.Estimate.Stop();
        return isOpen;
    }

    private void Visit(string text)
    {
        if (this.left.IsCancellationRequested)
        {
            return;
        }

        if (SyncCode.Parse(text) is not { } code)
        {
            this.workspace.Activity.Warn(Texts.Get("sync.notACode"));
            return;
        }

        if (this.workspace.Door!.Vault.Links.All(link => link.Device != code.Device))
        {
            this.workspace.Activity.Warn(Texts.Get("sync.notLinked"));
            return;
        }

        this.invitation?.Dispose();
        this.invitation = null;
        this.IsOpening = false;
        this.Code = string.Empty;
        this.CanOpenTunnel = false;
        this.IsVisiting = true;
        this.ShowState();
        _ = this.StayAsync(new SyncVisit(this.hub, code));
    }

    private async Task StayAsync(SyncVisit visit)
    {
        try
        {
            await visit.StayAsync(isReached => Dispatcher.UIThread.Post(() => this.NoteVisit(visit.Device, isReached)), this.left);
        }
        catch (OperationCanceledException)
        {
            // The page was closed.
        }
    }

    private void NoteVisit(string device, bool isReached)
    {
        this.isUnreachable = !isReached;
        if (!isReached)
        {
            this.syncedAt.Remove(device);
        }

        this.ShowState();
    }

    private void NoteSync(object? sender, SyncedEventArgs synced) => Dispatcher.UIThread.Post(() =>
    {
        this.syncedAt[synced.Device] = this.workspace.Place.Time.GetUtcNow();
        this.ShowState();
    });

    private void ShowState()
    {
        if (this.left.IsCancellationRequested || !this.workspace.IsOpen)
        {
            return;
        }

        this.OnPropertyChanged(nameof(this.HasNews));
        var now = this.workspace.Place.Time.GetUtcNow();
        var connected = this.workspace.Door!.Vault.Links
            .Where(link => this.syncedAt.TryGetValue(link.Device, out var at) && (now - at < ConnectedTime || this.hub.IsOnline(link.Device)))
            .ToList();
        this.IsConnected = connected.Count > 0;
        this.Status = this.IsConnected ? Texts.Format("sync.connected", string.Join(", ", connected.Select(link => link.DeviceName))) : this.DescribeWaiting();
        this.Detail = this.IsConnected ? this.DescribeProgress(connected.All(link => this.hub.IsUpToDate(link.Device))) : this.DescribeNextStep();
    }

    private string DescribeProgress(bool isUpToDate)
    {
        if (this.HasNews)
        {
            return Texts.Get("sync.news");
        }

        if (this.Conflicts.IsAny)
        {
            return Texts.Get("sync.decide");
        }

        return Texts.Get(isUpToDate ? "sync.same" : "sync.running");
    }

    private string DescribeWaiting() => Texts.Get((this.IsOpening, this.IsVisiting, this.isUnreachable) switch
    {
        (true, _, _) => "sync.opening",
        (_, true, true) => "sync.unreachable",
        (_, true, false) => "sync.searching",
        _ => "sync.waiting",
    });

    private string DescribeNextStep() => Texts.Get((this.IsOpening, this.IsVisiting, this.HasCode) switch
    {
        (true, _, _) => "sync.openingHelp",
        (_, true, _) => "sync.searchingHelp",
        (_, _, true) => "sync.showHelp",
        _ => "sync.scanHelp",
    });
}
