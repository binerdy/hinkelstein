using System.Net.Sockets;
using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Devices;

// The side that scans the QR code.
public static class LinkScan
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(4);

    public static bool IsLinkCode(string text) => LinkCode.Parse(text) is not null;

    // Links with a friend, or with a device of mine that already has a vault.
    public static async Task<LinkedDevice> LinkAsync(string code, OpenVault vault, ILinkDialog dialog, CancellationToken cancellation)
    {
        var session = vault.Session;
        var (client, connection) = await ConnectAsync(code, session.Own.Identity.Key, cancellation).ConfigureAwait(false);
        using (client)
        {
            await using var channel = connection.Channel;
            var conversation = new LinkConversation(connection, dialog, cancellation);
            var other = await conversation.IntroduceAsync(session.Introduce()).ConfigureAwait(false);
            var certificate = other.Certificate ?? throw new LinkRefusedException("The other device has no vault.");
            await conversation.AgreeAsync(other, certificate.Person == session.Person.Id, () => new LinkWelcome(IsAgreed: true)).ConfigureAwait(false);
            return vault.Devices.Add(certificate, other, channel);
        }
    }

    // Turns this device into another device of the same person. The vault arrives encrypted; the YubiKey opens it afterwards.
    public static async Task<Vault> JoinAsync(string code, VaultPlace place, string deviceName, ILinkDialog dialog, CancellationToken cancellation)
    {
        Vault.RequireEmpty(place);
        var seed = RandomNumberGenerator.GetBytes(KeyDerivation.KeySize);
        using var key = HybridSigningKey.FromSeed(seed);
        var (client, connection) = await ConnectAsync(code, key, cancellation).ConfigureAwait(false);
        using (client)
        {
            await using var channel = connection.Channel;
            var conversation = new LinkConversation(connection, dialog, cancellation);
            var other = await conversation.IntroduceAsync(new LinkIntroduction(deviceName, string.Empty, null)).ConfigureAwait(false);
            var welcome = await conversation.AgreeAsync(other, isMine: true, () => new LinkWelcome(IsAgreed: true)).ConfigureAwait(false);

            var isUsable = welcome is { NewCertificate.IsValid: true, VaultLock: not null }
                && welcome.NewCertificate.Person == other.Certificate?.Person
                && welcome.NewCertificate.DeviceKey.Span.SequenceEqual(key.PublicKey.Span)
                && welcome.VaultLock.IsSignedBy(welcome.NewCertificate.Person);
            if (!isUsable)
            {
                throw new LinkRefusedException("The other device did not hand over a vault.");
            }

            var device = LocalDevice.Create(place, seed, deviceName, welcome.NewCertificate!);
            device.SaveLink(DeviceList.CreateLink(other.Certificate!, other, channel, [welcome.VaultLock!.Vault]));
            return Vault.Join(place, device, welcome.VaultLock);
        }
    }

    private static async Task<(TcpClient Client, HandshakeResult Connection)> ConnectAsync(
        string code, HybridSigningKey me, CancellationToken cancellation)
    {
        var link = LinkCode.Parse(code) ?? throw new LinkRefusedException("This is not a link code.");
        using var secret = link.Secret;
        var client = await ReachAsync(link, cancellation).ConfigureAwait(false);
        var connection = await Handshake.StartAsync(client.GetStream(), secret, me, cancellation).ConfigureAwait(false);
        return Fingerprint.Of(connection.PeerKey.Span) == link.Device
            ? (client, connection)
            : throw new LinkRefusedException("Another device answered than the one that showed the code.");
    }

    private static async Task<TcpClient> ReachAsync(LinkCode link, CancellationToken cancellation)
    {
        foreach (var address in link.Addresses)
        {
            var client = new TcpClient();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(ConnectTimeout);
            try
            {
                await client.ConnectAsync(address, link.Port, timeout.Token).ConfigureAwait(false);
                return client;
            }
            catch (Exception exception) when (exception is SocketException or OperationCanceledException && !cancellation.IsCancellationRequested)
            {
                client.Dispose();
            }
        }

        throw new LinkRefusedException("The other device cannot be reached. Are both in the same network?");
    }
}
