using System.Net;
using System.Net.Sockets;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Devices;

// The side that shows the QR code. It accepts one device, once, for a few minutes.
public sealed class LinkOffer : IDisposable
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(3);

    private readonly OpenVault vault;
    private readonly TcpListener listener = new(IPAddress.Any, 0);
    private readonly SecretBytes secret = SecretBytes.Random(KeyDerivation.KeySize);

    public LinkOffer(OpenVault vault)
    {
        this.vault = vault;
        this.listener.Start(1);
        var port = ((IPEndPoint)this.listener.LocalEndpoint).Port;
        this.Code = new LinkCode(LocalNetwork.Addresses, port, vault.Session.Own.Identity.Id, this.secret).Print();
    }

    public string Code { get; }

    public async Task<LinkedDevice> AcceptAsync(ILinkDialog dialog, CancellationToken cancellation)
    {
        using var expiring = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        expiring.CancelAfter(Lifetime);
        using var client = await this.listener.AcceptTcpClientAsync(expiring.Token).ConfigureAwait(false);
        this.listener.Stop();

        var session = this.vault.Session;
        var connection = await Handshake.AnswerAsync(client.GetStream(), [this.secret], session.Own.Identity.Key, expiring.Token).ConfigureAwait(false);
        await using var channel = connection.Channel;
        var conversation = new LinkConversation(connection, dialog, cancellation);

        var other = await conversation.IntroduceAsync(session.Introduce()).ConfigureAwait(false);
        var certificate = other.Certificate ?? session.Person.Certify(connection.PeerKey);
        await conversation.AgreeAsync(other, certificate.Person == session.Person.Id, () => other.Certificate is null
            ? new LinkWelcome(IsAgreed: true, certificate, session.Vault.Lock)
            : new LinkWelcome(IsAgreed: true)).ConfigureAwait(false);
        return this.vault.Devices.Add(certificate, other, channel);
    }

    public void Dispose()
    {
        this.listener.Dispose();
        this.secret.Dispose();
    }
}
