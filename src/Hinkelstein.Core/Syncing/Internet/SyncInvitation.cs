using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Foundation.Tunnels;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Syncing.Internet;

// The side that shows the QR code.
public sealed class SyncInvitation(SyncHub hub, Vault vault) : IDisposable
{
    private readonly TunnelDoor door = new((stream, cancellation) => hub.AnswerAsync(stream, null, cancellation));

    // Without a tunnel the code still works in the same network.
    public string Code => new SyncCode(LocalNetwork.Addresses, hub.Port, vault.DeviceId, this.door.Host).Print();

    internal int Port => this.door.Port;

    public Task OpenTunnelAsync(TunnelProgram program, HttpClient http, CancellationToken cancellation) =>
        this.door.OpenAsync(program, http, vault.Place.Time, cancellation);

    public void Dispose() => this.door.Dispose();
}
