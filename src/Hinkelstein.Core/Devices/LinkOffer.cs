using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Foundation.Tunnels;
using Hinkelstein.Core.Syncing;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Devices;

// The side that shows the QR code. It accepts one device, once, for a few minutes.
public sealed class LinkOffer : IDisposable
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(3);

    private static readonly TimeSpan LongestOpening = TimeSpan.FromMinutes(12);
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(15);

    private readonly OpenVault vault;
    private readonly SyncHub? hub;
    private readonly Func<Func<OpenVault, Task<LinkedDevice>>, Task<LinkedDevice>> open;
    private readonly TcpListener listener = new(IPAddress.Any, 0);
    private readonly TunnelDoor door;
    private readonly int port;
    private readonly SecretBytes secret = SecretBytes.Random(KeyDerivation.KeySize);
    private readonly CancellationTokenSource expiring = new();
    private readonly TaskCompletionSource<HandshakeResult> connected = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool isLinked;
    private volatile bool isClosed;

    // With a hub, the new device can fetch its databases through the same tunnel.
    // A resting vault has to be opened for the moment in which both agree, because only then its keys are needed.
    public LinkOffer(OpenVault vault, SyncHub? hub = null, Func<Func<OpenVault, Task<LinkedDevice>>, Task<LinkedDevice>>? open = null)
    {
        this.vault = vault;
        this.hub = hub;
        this.open = open ?? (link => link(vault));
        this.listener.Start();
        this.port = ((IPEndPoint)this.listener.LocalEndpoint).Port;
        this.door = new TunnelDoor(this.ReceiveAsync);
    }

    public string Code => new LinkCode(LocalNetwork.Addresses, this.port, this.vault.Session.Own.Identity.Id, this.secret, this.door.Host).Print();

    internal int DoorPort => this.door.Port;

    // The code gets longer by the way through the internet, and its time starts anew.
    public async Task OpenTunnelAsync(TunnelProgram program, HttpClient http, CancellationToken cancellation)
    {
        this.expiring.CancelAfter(LongestOpening);
        try
        {
            await this.door.OpenAsync(program, http, this.vault.Session.Place.Time, cancellation).ConfigureAwait(false);
        }
        finally
        {
            if (!this.isClosed)
            {
                this.expiring.CancelAfter(Lifetime);
            }
        }
    }

    public async Task<LinkedDevice> AcceptAsync(ILinkDialog dialog, CancellationToken cancellation)
    {
        this.expiring.CancelAfter(Lifetime);
        try
        {
            var connection = await this.WaitForDeviceAsync(cancellation).ConfigureAwait(false);
            await using var channel = connection.Channel;
            var device = await this.LinkAsync(connection, dialog, cancellation).ConfigureAwait(false);
            this.isLinked = true;
            return device;
        }
        finally
        {
            this.finished.TrySetResult();
        }
    }

    public void Dispose()
    {
        this.isClosed = true;
        this.finished.TrySetResult();
        this.door.Dispose();
        this.listener.Dispose();
        this.expiring.Dispose();
        this.secret.Dispose();
    }

    private static async Task<LinkedDevice> WelcomeAsync(LinkConversation conversation, LinkIntroduction other, OpenVault opened)
    {
        var session = opened.Session;
        var certificate = other.Certificate ?? session.Person.Certify(conversation.PeerKey);
        var welcome = other.Certificate is null
            ? new LinkWelcome(IsAgreed: true, certificate, session.Vault.Lock)
            : opened.Devices.Welcome(certificate);
        var answer = await conversation.WelcomeAsync(welcome).ConfigureAwait(false);
        var device = opened.Devices.Add(certificate, other, conversation.Channel);
        opened.Devices.TakeOver(answer.VaultLock);
        return device;
    }

    private async Task<HandshakeResult> WaitForDeviceAsync(CancellationToken cancellation)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation, this.expiring.Token);
        _ = this.ListenAsync(stop.Token);
        try
        {
            return await this.connected.Task.WaitAsync(stop.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new TimeoutException("The code has expired.");
        }
        finally
        {
            this.connected.TrySetCanceled(CancellationToken.None);
            this.listener.Stop();
        }
    }

    private async Task<LinkedDevice> LinkAsync(HandshakeResult connection, ILinkDialog dialog, CancellationToken cancellation)
    {
        var conversation = new LinkConversation(connection, dialog, cancellation);
        var other = await conversation.IntroduceAsync(this.vault.Session.Introduce()).ConfigureAwait(false);
        await conversation.AskAsync(other, other.Certificate is null || other.Certificate.Person == this.vault.Session.PersonId).ConfigureAwait(false);
        return await this.open(opened => WelcomeAsync(conversation, other, opened)).ConfigureAwait(false);
    }

    private async Task ListenAsync(CancellationToken cancellation)
    {
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                _ = this.ReceiveAsync(await this.listener.AcceptTcpClientAsync(cancellation).ConfigureAwait(false));
            }
        }
        catch (Exception exception) when (exception is SocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException)
        {
            // The device is here or the time is over.
        }
    }

    private async Task ReceiveAsync(TcpClient client)
    {
        using (client)
        {
            await this.ReceiveAsync(client.GetStream(), CancellationToken.None).ConfigureAwait(false);
        }
    }

    // Whoever does not know the secret is sent away, and the code stays valid.
    private async Task ReceiveAsync(Stream stream, CancellationToken cancellation)
    {
        if (this.isLinked && this.hub is not null)
        {
            await this.hub.AnswerAsync(stream, null, cancellation).ConfigureAwait(false);
            return;
        }

        if (this.connected.Task.IsCompleted)
        {
            return;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(HandshakeTimeout);
        try
        {
            var connection = await Handshake.AnswerAsync(stream, [this.secret], this.vault.Session.Own.Identity.Key, timeout.Token).ConfigureAwait(false);
            if (this.connected.TrySetResult(connection))
            {
                await this.finished.Task.ConfigureAwait(false);
            }
            else
            {
                await connection.Channel.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or CryptographicException or OperationCanceledException or ObjectDisposedException)
        {
            // A stranger, or a device that found another way.
        }
    }
}
