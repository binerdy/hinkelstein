using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Networking;

namespace Hinkelstein.Core.Devices;

// What both sides of a new link say to each other, once their channel is safe.
internal sealed class LinkConversation(HandshakeResult connection, ILinkDialog dialog, CancellationToken cancellation)
{
    public SecureChannel Channel => connection.Channel;

    public ReadOnlyMemory<byte> PeerKey => connection.PeerKey;

    public async Task<LinkIntroduction> IntroduceAsync(LinkIntroduction me)
    {
        await this.SendAsync(me, DevicesJson.Default.LinkIntroduction).ConfigureAwait(false);
        var other = await this.ReceiveAsync(DevicesJson.Default.LinkIntroduction).ConfigureAwait(false);
        return other.Certificate is null || this.IsGenuine(other.Certificate)
            ? other
            : throw new LinkRefusedException("The certificate does not belong to the other device.");
    }

    public async Task<LinkWelcome> AgreeAsync(LinkIntroduction other, bool isMine, Func<LinkWelcome> welcome)
    {
        await this.AskAsync(other, isMine).ConfigureAwait(false);
        return await this.WelcomeAsync(welcome()).ConfigureAwait(false);
    }

    public async Task AskAsync(LinkIntroduction other, bool isMine)
    {
        if (!await dialog.ConfirmAsync(this.Channel.ComparisonCode, other.DeviceName, other.PersonName, isMine, cancellation).ConfigureAwait(false))
        {
            await this.WelcomeAsync(new LinkWelcome(IsAgreed: false)).ConfigureAwait(false);
        }
    }

    public async Task<LinkWelcome> WelcomeAsync(LinkWelcome mine)
    {
        await this.SendAsync(mine, DevicesJson.Default.LinkWelcome).ConfigureAwait(false);
        var answer = await this.ReceiveAsync(DevicesJson.Default.LinkWelcome).ConfigureAwait(false);
        return mine.IsAgreed && answer.IsAgreed ? answer : throw new LinkRefusedException("One of you did not agree.");
    }

    public bool IsGenuine(Certificate certificate) => certificate.IsValid && certificate.DeviceKey.Span.SequenceEqual(this.PeerKey.Span);

    private Task SendAsync<T>(T message, JsonTypeInfo<T> type) =>
        this.Channel.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message, type), cancellation);

    private async Task<T> ReceiveAsync<T>(JsonTypeInfo<T> type) =>
        JsonSerializer.Deserialize(await this.Channel.ReceiveAsync(cancellation).ConfigureAwait(false), type)
        ?? throw new InvalidDataException("The other side sent an empty message.");
}
