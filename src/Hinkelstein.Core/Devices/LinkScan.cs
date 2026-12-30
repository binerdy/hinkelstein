using System.Net.Sockets;
using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Networking;
using Hinkelstein.Core.Foundation.Tunnels;
using Hinkelstein.Core.Syncing;
using Hinkelstein.Core.Syncing.Internet;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Devices;

// The side that scans the QR code.
public static class LinkScan
{
    private static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(15);

    public static bool IsLinkCode(string text) => LinkCode.Parse(text) is not null;

    // Where the first sync finds the other device after linking.
    public static SyncCode WayTo(string code)
    {
        var link = LinkCode.Parse(code) ?? throw new LinkRefusedException("This is not a link code.");
        using var secret = link.Secret;
        return new SyncCode(link.Addresses, SyncHub.DefaultPort, link.Device, link.Tunnel);
    }

    // Links with a friend, or with a device of mine that already has a vault.
    public static async Task<LinkedDevice> LinkAsync(string code, OpenVault vault, ILinkDialog dialog, CancellationToken cancellation)
    {
        var session = vault.Session;
        var connection = await ConnectAsync(code, session.Own.Identity.Key, cancellation).ConfigureAwait(false);
        await using var channel = connection.Channel;
        var conversation = new LinkConversation(connection, dialog, cancellation);
        var other = await conversation.IntroduceAsync(session.Introduce()).ConfigureAwait(false);
        var certificate = other.Certificate ?? throw new LinkRefusedException("The other device has no vault.");
        var answer = await conversation.AgreeAsync(other, certificate.Person == session.Person.Id, () => vault.Devices.Welcome(certificate)).ConfigureAwait(false);
        var device = vault.Devices.Add(certificate, other, channel);
        vault.Devices.TakeOver(answer.VaultLock);
        return device;
    }

    // Turns this device into another device of the same person. The vault arrives encrypted; the YubiKey opens it afterwards.
    public static async Task<Vault> JoinAsync(string code, VaultPlace place, string deviceName, ILinkDialog dialog, CancellationToken cancellation)
    {
        Vault.RequireEmpty(place);
        var seed = RandomNumberGenerator.GetBytes(KeyDerivation.KeySize);
        using var key = HybridSigningKey.FromSeed(seed);
        var connection = await ConnectAsync(code, key, cancellation).ConfigureAwait(false);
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

    private static async Task<HandshakeResult> ConnectAsync(string code, HybridSigningKey me, CancellationToken cancellation)
    {
        var link = LinkCode.Parse(code) ?? throw new LinkRefusedException("This is not a link code.");
        using var secret = link.Secret;
        var connection = await ReachAsync(link, me, cancellation).ConfigureAwait(false);
        if (Fingerprint.Of(connection.PeerKey.Span) != link.Device)
        {
            await connection.Channel.DisposeAsync().ConfigureAwait(false);
            throw new LinkRefusedException("Another device answered than the one that showed the code.");
        }

        return connection;
    }

    private static async Task<HandshakeResult> ReachAsync(LinkCode link, HybridSigningKey me, CancellationToken cancellation)
    {
        try
        {
            return await ReachDirectlyAsync(link, me, cancellation).ConfigureAwait(false)
                ?? await GreetAsync(await WebSocketDoor.KnockAsync(WebSocketDoor.AddressOf(link.Tunnel), cancellation).ConfigureAwait(false), link, me, cancellation).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsTrouble(exception) && !cancellation.IsCancellationRequested)
        {
            throw new TimeoutException("The other device cannot be reached.", exception);
        }
    }

    // Null if only the tunnel is left. In a foreign network, somebody else may live at the same address.
    private static async Task<HandshakeResult?> ReachDirectlyAsync(LinkCode link, HybridSigningKey me, CancellationToken cancellation)
    {
        try
        {
            return await GreetAsync(await DirectWay.FindAsync(link.Addresses, link.Port, cancellation).ConfigureAwait(false), link, me, cancellation).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsTrouble(exception) && link.Tunnel.Length > 0 && !cancellation.IsCancellationRequested)
        {
            return null;
        }
    }

    private static async Task<HandshakeResult> GreetAsync(Stream stream, LinkCode link, HybridSigningKey me, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(HandshakeTimeout);
        try
        {
            return await Handshake.StartAsync(stream, link.Secret, me, timeout.Token).ConfigureAwait(false);
        }
        catch
        {
            await stream.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static bool IsTrouble(Exception exception) =>
        exception is SocketException or IOException or InvalidDataException or CryptographicException or OperationCanceledException;
}
