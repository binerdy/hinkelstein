using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Foundation.Tunnels;
using Hinkelstein.Core.Syncing;

namespace Hinkelstein.App.Devices;

// Shows the code at once for the same network. The way through the internet follows, and with it the same code works from anywhere.
public sealed partial class LinkPage : Page, IDisposable
{
    private readonly Workspace workspace;
    private readonly CancellationTokenSource leaving = new();
    private readonly CancellationToken left;
    private readonly HashSet<string> synced = [];
    private LinkOffer? offer;
    private LinkedDevice? device;

    public LinkPage(Workspace workspace)
    {
        this.workspace = workspace;
        this.left = this.leaving.Token;
        if (workspace.Sync is { } hub)
        {
            hub.Synced += this.NoteSync;
        }
    }

    public override string Title => Texts.Get("link.title");

    // Nobody touches this device while the other one is being set up.
    public override TimeSpan? Patience => this.HasCode ? TimeSpan.FromMinutes(20) : null;

    public override bool IsWaiting => this.HasCode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCode))]
    public partial string Code { get; private set; } = string.Empty;

    public bool HasCode => this.Code.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(Detail), nameof(CanOpenTunnel), nameof(CanRenew))]
    public partial LinkState State { get; private set; }

    public string Status => Texts.Format($"link.{this.State}", this.device?.Name);

    public string Detail => Texts.Get($"link.{this.State}Help");

    public bool CanOpenTunnel => this.State == LinkState.Near && TunnelDesk.IsPossibleHere;

    public bool CanRenew => this.State is LinkState.Expired or LinkState.Failed;

    public override void Leave() => this.Dispose();

    public void Dispose()
    {
        if (this.workspace.Sync is { } hub)
        {
            hub.Synced -= this.NoteSync;
        }

        if (!this.left.IsCancellationRequested)
        {
            this.leaving.Cancel();
        }

        this.leaving.Dispose();
        this.offer?.Dispose();
    }

    [RelayCommand]
    public async Task ShowCodeAsync()
    {
        this.offer?.Dispose();
        var shown = this.offer = new LinkOffer(this.workspace.Open, this.workspace.Sync);
        var linking = this.LinkAsync(shown);
        this.Code = shown.Code;
        this.State = LinkState.Near;
        if (await new TunnelDesk(this.workspace).FindAsync(this.left) is { } program && this.offer == shown)
        {
            await this.OpenTunnelAsync(shown, program);
        }

        await linking;
    }

    [RelayCommand]
    private async Task UseInternetAsync()
    {
        if (await new TunnelDesk(this.workspace).PrepareAsync(this.left) is { } program && this.offer is { } shown && this.State == LinkState.Near)
        {
            await this.OpenTunnelAsync(shown, program);
        }
    }

    [RelayCommand]
    private async Task CopyCodeAsync()
    {
        await this.workspace.Clipboard.CopyAsync(this.Code);
        this.workspace.Activity.Tell(Texts.Get("link.copied"));
    }

    private async Task OpenTunnelAsync(LinkOffer shown, TunnelProgram program)
    {
        this.State = LinkState.Opening;
        var isOpen = await TunnelDesk.TryAsync(() => shown.OpenTunnelAsync(program, TunnelDesk.Http, this.left));
        if (this.offer == shown && this.State == LinkState.Opening && !this.left.IsCancellationRequested)
        {
            this.Code = shown.Code;
            this.State = isOpen ? LinkState.Anywhere : LinkState.Near;
        }
    }

    private async Task LinkAsync(LinkOffer shown)
    {
        var end = LinkState.Failed;
        try
        {
            this.device = await shown.AcceptAsync(new LinkQuestions(this.workspace), this.left);
            end = LinkState.Linked;
        }
        catch (TimeoutException)
        {
            end = LinkState.Expired;
        }
        catch (Exception exception) when (LinkQuestions.IsTrouble(exception))
        {
            // The page tells that it failed.
        }

        if (this.offer == shown && !this.left.IsCancellationRequested)
        {
            this.Code = string.Empty;
            this.State = end;
            if (end == LinkState.Linked)
            {
                this.workspace.Change(vault => vault.Refresh());
                this.ShowProgress();
            }
        }
    }

    private void NoteSync(object? sender, SyncedEventArgs args) => Dispatcher.UIThread.Post(() =>
    {
        this.synced.Add(args.Device);
        this.ShowProgress();
    });

    private void ShowProgress()
    {
        if (this.State == LinkState.Linked && this.synced.Contains(this.device!.Id))
        {
            this.State = LinkState.Same;
        }
    }
}
