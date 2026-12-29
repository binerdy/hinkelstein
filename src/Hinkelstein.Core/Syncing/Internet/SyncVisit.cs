using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Foundation.Tunnels;

namespace Hinkelstein.Core.Syncing.Internet;

// The side that scanned the QR code. Tries the direct way first and stays with the way that worked.
public sealed class SyncVisit(SyncHub hub, SyncCode code)
{
    private static readonly TimeSpan RoundTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan Glance = TimeSpan.FromMilliseconds(250);

    private bool usesTunnel;

    public string Device => code.Device;

    // Syncs until it is cancelled: at once after a change here, and every few seconds to fetch changes from there.
    public async Task StayAsync(Action<bool> tellWhetherReached, CancellationToken cancellation)
    {
        while (!cancellation.IsCancellationRequested)
        {
            var isReached = await this.TrySyncAsync(cancellation).ConfigureAwait(false);
            tellWhetherReached(isReached);
            var waited = TimeSpan.Zero;
            do
            {
                await Task.Delay(Glance, cancellation).ConfigureAwait(false);
                waited += Glance;
            }
            while (waited < Pause && (!isReached || hub.IsUpToDate(code.Device)));
        }
    }

    public async Task<SyncResult> SyncAsync(CancellationToken cancellation)
    {
        if (!this.usesTunnel)
        {
            try
            {
                var direct = await DirectWay.FindAsync(code.Addresses, code.Port, cancellation).ConfigureAwait(false);
                await using (direct.ConfigureAwait(false))
                {
                    return await hub.SyncWithAsync(code.Device, direct, null, cancellation).ConfigureAwait(false);
                }
            }
            catch (Exception exception) when (IsTrouble(exception) && code.Tunnel.Length > 0 && !cancellation.IsCancellationRequested)
            {
                this.usesTunnel = true;
            }
        }

        if (code.Tunnel.Length == 0)
        {
            throw new IOException("There is no tunnel.");
        }

        var stream = await WebSocketDoor.KnockAsync(WebSocketDoor.AddressOf(code.Tunnel), cancellation).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            return await hub.SyncWithAsync(code.Device, stream, null, cancellation).ConfigureAwait(false);
        }
    }

    // In a foreign network, somebody else may live at the same address. That one fails the handshake.
    private static bool IsTrouble(Exception exception) =>
        exception is SocketException or IOException or InvalidDataException or CryptographicException or OperationCanceledException or JsonException;

    private async Task<bool> TrySyncAsync(CancellationToken cancellation)
    {
        using var round = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        round.CancelAfter(RoundTimeout);
        try
        {
            await this.SyncAsync(round.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when ((IsTrouble(exception) || exception is InvalidOperationException) && !cancellation.IsCancellationRequested)
        {
            this.usesTunnel = false;
            return false;
        }
    }
}
