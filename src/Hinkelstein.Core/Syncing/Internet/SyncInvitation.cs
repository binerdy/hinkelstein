using System.Net;
using System.Net.Sockets;
using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Syncing.Internet;

// The side that shows the QR code. Its tunnel exists only as long as this object.
public sealed class SyncInvitation : IDisposable
{
    private const int MostVisitors = 16;

    private static readonly TimeSpan GreetingTimeout = TimeSpan.FromSeconds(15);

    private readonly SyncHub hub;
    private readonly Vault vault;
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource stopping = new();
    private QuickTunnel? tunnel;
    private int visitors;

    public SyncInvitation(SyncHub hub, Vault vault)
    {
        this.hub = hub;
        this.vault = vault;
        this.listener.Start();
        _ = this.AcceptAsync();
    }

    // Without a tunnel the code still works in the same network.
    public string Code => new SyncCode(LocalNetwork.Addresses, this.hub.Port, this.vault.DeviceId, this.tunnel?.Host ?? string.Empty).Print();

    internal int Port => ((IPEndPoint)this.listener.LocalEndpoint).Port;

    public async Task OpenTunnelAsync(TunnelProgram program, HttpClient http, CancellationToken cancellation)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation, this.stopping.Token);
        var opened = await QuickTunnel.OpenAsync(program.File, this.Port, stop.Token).ConfigureAwait(false);
        try
        {
            await TunnelName.WaitUntilKnownAsync(opened.Host, http, this.vault.Place.Time, stop.Token).ConfigureAwait(false);
            this.tunnel = opened;
            stop.Token.ThrowIfCancellationRequested();
        }
        catch
        {
            opened.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        this.stopping.Cancel();
        this.tunnel?.Dispose();
        this.listener.Dispose();
        this.stopping.Dispose();
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (!this.stopping.IsCancellationRequested)
            {
                _ = this.ReceiveAsync(await this.listener.AcceptTcpClientAsync(this.stopping.Token).ConfigureAwait(false));
            }
        }
        catch (Exception exception) when (exception is SocketException or OperationCanceledException or ObjectDisposedException)
        {
            // The page was closed.
        }
    }

    private async Task ReceiveAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                if (Interlocked.Increment(ref this.visitors) > MostVisitors)
                {
                    return;
                }

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(this.stopping.Token);
                timeout.CancelAfter(GreetingTimeout);
                if (await WebSocketDoor.AnswerAsync(client.GetStream(), timeout.Token).ConfigureAwait(false) is { } stream)
                {
                    await using (stream.ConfigureAwait(false))
                    {
                        await this.hub.AnswerAsync(stream, null, this.stopping.Token).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or OperationCanceledException or ObjectDisposedException)
            {
                // The visitor left, spoke nonsense or was too slow.
            }
            finally
            {
                Interlocked.Decrement(ref this.visitors);
            }
        }
    }
}
