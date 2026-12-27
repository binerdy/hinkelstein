using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.Networking;

internal sealed class SecureChannel : IAsyncDisposable
{
    private const int TagSize = 16;
    private const int NonceSize = 12;
    private const int LargestFrame = 64 * 1024 * 1024;

    private readonly Wire wire;
    private readonly SecretBytes secret;
    private readonly AesGcm sending;
    private readonly AesGcm receiving;
    private ulong sent;
    private ulong received;

    public SecureChannel(Wire wire, SecretBytes secret, bool isInitiator)
    {
        this.wire = wire;
        this.secret = secret;
        this.sending = this.CreateCipher(isInitiator ? "initiator" : "responder");
        this.receiving = this.CreateCipher(isInitiator ? "responder" : "initiator");
    }

    // Six digits both people compare. Someone in the middle would hold two different secrets and so two different codes.
    public string ComparisonCode
    {
        get
        {
            using var code = this.Export("comparison code");
            var number = BinaryPrimitives.ReadUInt64BigEndian(code.Span) % 1_000_000;
            return number.ToString("000 000", CultureInfo.InvariantCulture);
        }
    }

    public SecretBytes Export(string purpose) => KeyDerivation.Derive(this.secret.Span, $"hinkelstein/channel/export/{purpose}/v1");

    public Task SendAsync(ReadOnlySpan<byte> message, CancellationToken cancellation)
    {
        var frame = new byte[message.Length + TagSize];
        this.sending.Encrypt(Nonce(this.sent++), message, frame.AsSpan(0, message.Length), frame.AsSpan(message.Length));
        return this.wire.WriteAsync(frame, cancellation);
    }

    public async Task<byte[]> ReceiveAsync(CancellationToken cancellation)
    {
        var frame = await this.wire.ReadAsync(LargestFrame, cancellation).ConfigureAwait(false);
        if (frame.Length < TagSize)
        {
            throw new InvalidDataException("The frame is too short.");
        }

        var message = new byte[frame.Length - TagSize];
        this.receiving.Decrypt(Nonce(this.received++), frame.AsSpan(0, message.Length), frame.AsSpan(message.Length), message);
        return message;
    }

    public async ValueTask DisposeAsync()
    {
        this.sending.Dispose();
        this.receiving.Dispose();
        this.secret.Dispose();
        await this.wire.DisposeAsync().ConfigureAwait(false);
    }

    private static byte[] Nonce(ulong counter)
    {
        var nonce = new byte[NonceSize];
        BinaryPrimitives.WriteUInt64BigEndian(nonce.AsSpan(NonceSize - sizeof(ulong)), counter);
        return nonce;
    }

    private AesGcm CreateCipher(string direction)
    {
        using var key = KeyDerivation.Derive(this.secret.Span, $"hinkelstein/channel/{direction}/v1");
        return new AesGcm(key.Span, TagSize);
    }
}
