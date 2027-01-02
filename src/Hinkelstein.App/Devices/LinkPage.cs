using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Foundation.Tunnels;
using Hinkelstein.Core.Syncing;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Devices;

// While the way through the internet opens, the code waits: scanned too early, it would lead nowhere from another network.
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
        this.Estimate = new OpeningEstimate(workspace.Place.Time);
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
    [NotifyPropertyChangedFor(nameof(HasCode), nameof(ShowsCode))]
    public partial string Code { get; private set; } = string.Empty;

    public bool HasCode => this.Code.Length > 0;

    public bool ShowsCode => this.HasCode && !this.IsHeldBack;

    public OpeningEstimate Estimate { get; }

    public bool IsOpening => this.State == LinkState.Opening;

    public bool IsHeldBack => this.IsOpening && !this.IsEarly;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(Detail), nameof(CanOpenTunnel), nameof(CanRenew), nameof(ShowsCode), nameof(IsOpening), nameof(IsHeldBack))]
    public partial LinkState State { get; internal set; }

    public string Status => Texts.Format($"link.{this.Text}", this.device?.Name);

    public string Detail => Texts.Get($"link.{this.Text}Help");

    public bool CanOpenTunnel => this.State == LinkState.Near && TunnelDesk.IsPossibleHere;

    public bool CanRenew => this.State is LinkState.Expired or LinkState.Failed;

    // The user knows that both devices are in the same network and does not want to wait.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Status), nameof(Detail), nameof(ShowsCode), nameof(IsHeldBack))]
    private partial bool IsEarly { get; set; }

    private string Text => this.IsOpening && this.IsEarly ? "Early" : $"{this.State}";

    public override void Leave() => this.Dispose();

    // The code is a secret.
    public override void Forget()
    {
        if (this.HasCode)
        {
            this.workspace.Navigator.Back();
        }
    }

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
        this.Estimate.Stop();
        this.offer?.Dispose();
    }

    [RelayCommand]
    public async Task ShowCodeAsync()
    {
        this.offer?.Dispose();
        var shown = this.offer = new LinkOffer(this.workspace.Open, this.workspace.Sync, this.OpenAsync);
        var linking = this.LinkAsync(shown);
        this.Code = shown.Code;
        this.State = LinkState.Near;
        this.IsEarly = false;
        if (await this.workspace.Tunnels.FindAsync(this.left) is { } program && this.offer == shown)
        {
            await this.OpenTunnelAsync(shown, program);
        }

        await linking;
    }

    [RelayCommand]
    private async Task UseInternetAsync()
    {
        if (await this.workspace.Tunnels.PrepareAsync(this.left) is { } program && this.offer is { } shown && this.State == LinkState.Near)
        {
            await this.OpenTunnelAsync(shown, program);
        }
    }

    [RelayCommand]
    private void ShowEarly() => this.IsEarly = true;

    [RelayCommand]
    private async Task CopyCodeAsync()
    {
        await this.workspace.Clipboard.CopyAsync(this.Code);
        this.workspace.Activity.Tell(Texts.Get("link.copied"));
    }

    partial void OnStateChanged(LinkState value)
    {
        if (value == LinkState.Opening)
        {
            this.Estimate.Start();
        }
        else
        {
            this.Estimate.Stop();
        }
    }

    private async Task OpenTunnelAsync(LinkOffer shown, TunnelProgram program)
    {
        this.State = LinkState.Opening;
        var isOpen = await TunnelDesk.TryAsync(() => shown.OpenTunnelAsync(program, this.workspace.Tunnels.Http, this.left));
        if (this.offer == shown && this.State == LinkState.Opening && !this.left.IsCancellationRequested)
        {
            this.Code = shown.Code;
            this.State = isOpen ? LinkState.Anywhere : LinkState.Near;
        }
    }

    // Both users have agreed, so now the YubiKey lets the other device in.
    private Task<LinkedDevice> OpenAsync(Func<OpenVault, Task<LinkedDevice>> link) => Dispatcher.UIThread.InvokeAsync(async () =>
    {
        LinkedDevice? linked = null;
        var isDone = await this.workspace.WakeAsync(async _ => linked = await link(this.workspace.Open));
        return isDone ? linked! : throw new LinkRefusedException("The YubiKey did not confirm it.");
    });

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
