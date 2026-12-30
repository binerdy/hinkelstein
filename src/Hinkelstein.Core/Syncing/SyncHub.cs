using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Syncing;

// Finds linked devices in the local network and syncs with them. Runs with a locked vault too.
public sealed class SyncHub : IAsyncDisposable
{
    public const int DefaultPort = 47474;

    private const int MostStrangersAtOnce = 16;

    private static readonly TimeSpan BeaconInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan OnlineTimeout = TimeSpan.FromSeconds(16);
    private static readonly TimeSpan RegularInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan PauseAfterTrouble = TimeSpan.FromSeconds(1);

    private readonly Vault vault;
    private readonly string appVersion;
    private readonly TimeProvider time;
    private readonly TcpListener listener;
    private readonly UdpClient beacons;
    private readonly CancellationTokenSource stopping = new();
    private readonly ConcurrentDictionary<string, PeerPresence> peers = [];
    private readonly ConcurrentDictionary<Task, string> conversations = [];
    private readonly SemaphoreSlim oneAtATime = new(1);
    private readonly SemaphoreSlim handshakes = new(MostStrangersAtOnce);
    private Task running = Task.CompletedTask;
    private long changes;

    public SyncHub(Vault vault, string appVersion)
    {
        this.vault = vault;
        this.appVersion = appVersion;
        this.time = vault.Place.Time;
        this.listener = Listen();
        this.beacons = OpenBeaconSocket();
    }

    public event EventHandler<SyncedEventArgs>? Synced;

    public event EventHandler? PresenceChanged;

    // A removed device of mine has deleted its copy.
    public event EventHandler<SyncedEventArgs>? CopyErased;

    public int Port => ((IPEndPoint)this.listener.LocalEndpoint).Port;

    public void Start() => this.running = Task.WhenAll(this.AcceptAsync(), this.SendBeaconsAsync(), this.HearBeaconsAsync());

    public bool IsOnline(string device) =>
        this.peers.TryGetValue(device, out var peer) && this.time.GetUtcNow() - peer.HeardAt < OnlineTimeout;

    // Both have the same, as far as this device knows.
    public bool IsUpToDate(string device) =>
        this.peers.TryGetValue(device, out var peer) && peer.SyncedChanges == Interlocked.Read(ref this.changes);

    // Linked devices that are online get the change within one beacon interval.
    public void NoteChange() => Interlocked.Increment(ref this.changes);

    public async Task<SyncResult> SyncWithAsync(string device, string host, int port, CancellationToken cancellation)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(host, port, cancellation).ConfigureAwait(false);
        return await this.SyncWithAsync(device, client.GetStream(), host, cancellation).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await this.stopping.CancelAsync().ConfigureAwait(false);
        this.listener.Dispose();
        this.beacons.Dispose();
        await this.running.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        // The last words of a conversation still go into the vault, which may be gone right after this.
        await Task.WhenAll(this.conversations.Keys).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        this.stopping.Dispose();
        this.oneAtATime.Dispose();
        this.handshakes.Dispose();
    }

    // The host is unknown when the connection comes through a tunnel.
    internal async Task<SyncResult> SyncWithAsync(string device, Stream stream, string? host, CancellationToken cancellation)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(this.stopping.Token, cancellation);
        return await this.HoldAsync(this.CallAsync(device, stream, host, stop.Token)).ConfigureAwait(false);
    }

    internal async Task AnswerAsync(Stream stream, string? host, CancellationToken cancellation)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(this.stopping.Token, cancellation);
        stop.CancelAfter(ConnectionTimeout);
        await this.HoldAsync(this.ListenAsync(stream, host, stop.Token)).ConfigureAwait(false);
    }

    private static TcpListener Listen()
    {
        var preferred = new TcpListener(IPAddress.Any, DefaultPort);
        try
        {
            preferred.Start();
            return preferred;
        }
        catch (SocketException)
        {
            preferred.Dispose();
            var other = new TcpListener(IPAddress.Any, 0);
            other.Start();
            return other;
        }
    }

    private static UdpClient OpenBeaconSocket()
    {
        var socket = new UdpClient { EnableBroadcast = true };
        socket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        socket.Client.Bind(new IPEndPoint(IPAddress.Any, DefaultPort));
        return socket;
    }

    private static bool IsNetworkTrouble(Exception exception) =>
        exception is IOException or SocketException or CryptographicException or InvalidDataException or OperationCanceledException or System.Text.Json.JsonException;

    private async Task AcceptAsync()
    {
        while (!this.stopping.IsCancellationRequested)
        {
            try
            {
                var client = await this.listener.AcceptTcpClientAsync(this.stopping.Token).ConfigureAwait(false);
                _ = this.AnswerAsync(client);
            }
            catch (SocketException)
            {
                await Task.Delay(PauseAfterTrouble, this.time, this.stopping.Token).ConfigureAwait(false);
            }
        }
    }

    private async Task AnswerAsync(TcpClient client)
    {
        using (client)
        {
            await this.AnswerAsync(client.GetStream(), ((IPEndPoint)client.Client.RemoteEndPoint!).Address.ToString(), this.stopping.Token).ConfigureAwait(false);
        }
    }

    private async Task<T> HoldAsync<T>(Task<T> conversation)
    {
        this.conversations.TryAdd(conversation, string.Empty);
        try
        {
            return await conversation.ConfigureAwait(false);
        }
        finally
        {
            this.conversations.TryRemove(conversation, out _);
        }
    }

    private async Task<SyncResult> CallAsync(string device, Stream stream, string? host, CancellationToken cancellation)
    {
        var link = this.vault.Device.FindLink(device) ?? this.vault.Device.FindDismissed(device)?.Link ?? throw new InvalidOperationException("This device is not linked.");
        using var shared = SecretBytes.CopyOf(link.BeaconKey.Span);
        var connection = await Handshake.StartAsync(stream, shared, this.vault.Device.Identity.Key, cancellation).ConfigureAwait(false);
        return await this.ConverseAsync(connection, host, cancellation).ConfigureAwait(false);
    }

    private async Task<bool> ListenAsync(Stream stream, string? host, CancellationToken cancellation)
    {
        var shared = this.vault.Links.Concat(this.LinksToDismissed()).Select(link => SecretBytes.CopyOf(link.BeaconKey.Span)).ToList();
        try
        {
            var connection = await this.ShakeHandsAsync(stream, shared).ConfigureAwait(false);
            await this.ConverseAsync(connection, host, cancellation).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (IsNetworkTrouble(exception))
        {
            // The other device left or was a stranger; the next beacon brings another chance.
            return false;
        }
        finally
        {
            foreach (var secret in shared)
            {
                secret.Dispose();
            }
        }
    }

    private async Task<HandshakeResult> ShakeHandsAsync(Stream stream, List<SecretBytes> shared)
    {
        if (!await this.handshakes.WaitAsync(0, this.stopping.Token).ConfigureAwait(false))
        {
            throw new IOException("Too many strangers are knocking.");
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(this.stopping.Token);
            timeout.CancelAfter(HandshakeTimeout);
            return await Handshake.AnswerAsync(stream, shared, this.vault.Device.Identity.Key, timeout.Token).ConfigureAwait(false);
        }
        finally
        {
            this.handshakes.Release();
        }
    }

    private async Task<SyncResult> ConverseAsync(HandshakeResult connection, string? host, CancellationToken cancellation)
    {
        await using var channel = connection.Channel;
        var device = Fingerprint.Of(connection.PeerKey.Span);
        if (this.vault.Device.FindDismissed(device) is { } dismissed)
        {
            return await this.SayFarewellAsync(dismissed, channel, cancellation).ConfigureAwait(false);
        }

        var link = this.vault.Device.FindLink(device) ?? throw new InvalidDataException("This device is not linked.");
        var changesBefore = Interlocked.Read(ref this.changes);
        var result = await new SyncConversation(this.vault, link, channel, this.appVersion).RunAsync(cancellation).ConfigureAwait(false);

        var now = this.time.GetUtcNow();
        this.vault.Device.UpdateLink(device, current => current with { Address = host ?? current.Address, AppVersion = result.AppVersion, LastSeen = now });
        this.NoteConversation(device, changesBefore);
        this.Synced?.Invoke(this, new SyncedEventArgs(device, result));
        if (result.HasNews)
        {
            // Passes news on to devices the sender does not know.
            this.NoteChange();
        }

        return result;
    }

    private async Task<SyncResult> SayFarewellAsync(DismissedDevice dismissed, SecureChannel channel, CancellationToken cancellation)
    {
        this.NoteConversation(dismissed.Link.Device, Interlocked.Read(ref this.changes));
        var result = new SyncResult(string.Empty, dismissed.Link.DeviceName, HasNews: false);
        if (await new FarewellConversation(this.vault, dismissed, channel, this.appVersion).RunAsync(cancellation).ConfigureAwait(false))
        {
            this.vault.Device.Dismiss(dismissed with { IsErased = true });
            this.CopyErased?.Invoke(this, new SyncedEventArgs(dismissed.Link.Device, result));
        }

        return result;
    }

    private IEnumerable<Link> LinksToDismissed() => this.vault.Device.Dismissed.Where(dismissed => !dismissed.IsErased).Select(dismissed => dismissed.Link);

    private void NoteConversation(string device, long changesBefore)
    {
        var now = this.time.GetUtcNow();
        this.peers.AddOrUpdate(
            device,
            _ => new PeerPresence(now, now, changesBefore),
            (_, known) => known with { SyncedAt = now, SyncedChanges = changesBefore });
    }

    private async Task SendBeaconsAsync()
    {
        while (!this.stopping.IsCancellationRequested)
        {
            var beacon = Beacon.Create(this.vault.DeviceId, (ushort)this.Port, this.vault.Links);
            foreach (var address in LocalNetwork.BroadcastAddresses)
            {
                try
                {
                    await this.beacons.SendAsync(beacon, new IPEndPoint(address, DefaultPort), this.stopping.Token).ConfigureAwait(false);
                }
                catch (SocketException)
                {
                    // Some virtual networks refuse broadcasts; the real one still gets its beacon.
                }
            }

            this.PresenceChanged?.Invoke(this, EventArgs.Empty);
            await Task.Delay(BeaconInterval, this.time, this.stopping.Token).ConfigureAwait(false);
        }
    }

    private async Task HearBeaconsAsync()
    {
        while (!this.stopping.IsCancellationRequested)
        {
            try
            {
                var heard = await this.beacons.ReceiveAsync(this.stopping.Token).ConfigureAwait(false);
                if (Beacon.Recognise(heard.Buffer, [.. this.vault.Links, .. this.LinksToDismissed()]) is var (link, port))
                {
                    this.Greet(link.Device, heard.RemoteEndPoint.Address.ToString(), port);
                }
            }
            catch (SocketException)
            {
                // Windows reports unreachable receivers of earlier beacons here.
            }
        }
    }

    private void Greet(string device, string host, int port)
    {
        var now = this.time.GetUtcNow();
        var peer = this.peers.AddOrUpdate(
            device, _ => new PeerPresence(now, DateTimeOffset.MinValue, -1), (_, known) => known with { HeardAt = now });
        if (now - peer.SyncedAt > RegularInterval || peer.SyncedChanges != Interlocked.Read(ref this.changes))
        {
            _ = this.TrySyncAsync(device, host, port);
        }
    }

    private async Task TrySyncAsync(string device, string host, int port)
    {
        if (!await this.oneAtATime.WaitAsync(0, this.stopping.Token).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(this.stopping.Token);
            timeout.CancelAfter(ConnectionTimeout);
            await this.SyncWithAsync(device, host, port, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsNetworkTrouble(exception))
        {
            // Tried again at the next beacon.
        }
        finally
        {
            this.oneAtATime.Release();
        }
    }
}
