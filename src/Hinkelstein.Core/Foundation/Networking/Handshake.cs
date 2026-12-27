using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.Networking;

// SIGMA-I, the pattern behind TLS 1.3 and IKEv2, with hybrid keys: first agree on a fresh secret, then prove who you are inside it.
// Both sides also mix in a secret they already share, from the QR code or from linking, so recorded traffic stays safe even if
// both key exchanges fall one day.
internal static class Handshake
{
    private const int NonceSize = 32;
    private const int LargestFrame = 16 * 1024;
    private const string InitiatorContext = "handshake initiator";
    private const string ResponderContext = "handshake responder";

    private static ReadOnlySpan<byte> Magic => "HINK1"u8;

    public static async Task<HandshakeResult> StartAsync(
        Stream stream, SecretBytes sharedBefore, HybridSigningKey me, CancellationToken cancellation)
    {
        var wire = new Wire(stream);
        using var ephemeral = HybridEncryptionKey.Random();
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        byte[] opening = [.. Magic, .. nonce, .. TagFor(sharedBefore, nonce), .. ephemeral.PublicKey.Span];
        await wire.WriteAsync(opening, cancellation).ConfigureAwait(false);

        var reply = await wire.ReadAsync(LargestFrame, cancellation).ConfigureAwait(false);
        using var fresh = ephemeral.Decapsulate(reply.AsSpan(NonceSize));
        var transcript = SHA512.HashData([.. opening, .. reply]);
        var channel = new SecureChannel(wire, Combine(fresh, sharedBefore, transcript), isInitiator: true);

        var peer = await ReceiveProofAsync(channel, transcript, ResponderContext, cancellation).ConfigureAwait(false);
        await SendProofAsync(channel, transcript, me, InitiatorContext, cancellation).ConfigureAwait(false);
        return new HandshakeResult(channel, peer);
    }

    // Strangers get no answer at all: only someone who knows one of our shared secrets can produce the tag.
    public static async Task<HandshakeResult> AnswerAsync(
        Stream stream, IReadOnlyList<SecretBytes> candidates, HybridSigningKey me, CancellationToken cancellation)
    {
        var wire = new Wire(stream);
        var opening = await wire.ReadAsync(LargestFrame, cancellation).ConfigureAwait(false);
        var tagStart = Magic.Length + NonceSize;
        var keyStart = tagStart + HMACSHA256.HashSizeInBytes;
        if (opening.Length != keyStart + HybridEncryptionKey.PublicKeySize || !opening.AsSpan().StartsWith(Magic))
        {
            throw new InvalidDataException("This is not a Hinkelstein handshake.");
        }

        var nonce = opening.AsSpan(Magic.Length, NonceSize).ToArray();
        var sharedBefore = candidates.FirstOrDefault(candidate =>
                CryptographicOperations.FixedTimeEquals(TagFor(candidate, nonce), opening.AsSpan(tagStart, HMACSHA256.HashSizeInBytes)))
            ?? throw new InvalidDataException("A stranger tried to connect.");

        var (ciphertext, fresh) = HybridEncryptionKey.Encapsulate(opening.AsSpan(keyStart));
        using (fresh)
        {
            byte[] reply = [.. RandomNumberGenerator.GetBytes(NonceSize), .. ciphertext];
            await wire.WriteAsync(reply, cancellation).ConfigureAwait(false);
            var transcript = SHA512.HashData([.. opening, .. reply]);
            var channel = new SecureChannel(wire, Combine(fresh, sharedBefore, transcript), isInitiator: false);

            await SendProofAsync(channel, transcript, me, ResponderContext, cancellation).ConfigureAwait(false);
            var peer = await ReceiveProofAsync(channel, transcript, InitiatorContext, cancellation).ConfigureAwait(false);
            return new HandshakeResult(channel, peer);
        }
    }

    private static byte[] TagFor(SecretBytes sharedBefore, byte[] nonce)
    {
        using var key = KeyDerivation.Derive(sharedBefore.Span, "hinkelstein/handshake/tag/v1");
        return HMACSHA256.HashData(key.Span, nonce);
    }

    private static SecretBytes Combine(SecretBytes fresh, SecretBytes sharedBefore, byte[] transcript)
    {
        using var both = SecretBytes.TakeOver((byte[])[.. fresh.Span, .. sharedBefore.Span]);
        return KeyDerivation.Derive(both.Span, "hinkelstein/handshake/v1", KeyDerivation.KeySize, transcript);
    }

    private static Task SendProofAsync(
        SecureChannel channel, byte[] transcript, HybridSigningKey me, string context, CancellationToken cancellation) =>
        channel.SendAsync([.. me.PublicKey.Span, .. me.Sign([.. transcript, .. me.PublicKey.Span], context)], cancellation);

    private static async Task<ReadOnlyMemory<byte>> ReceiveProofAsync(
        SecureChannel channel, byte[] transcript, string context, CancellationToken cancellation)
    {
        var proof = await channel.ReceiveAsync(cancellation).ConfigureAwait(false);
        var isProven = proof.Length == HybridSigningKey.PublicKeySize + HybridSigningKey.SignatureSize
            && HybridSigningKey.Verify(
                proof.AsSpan(0, HybridSigningKey.PublicKeySize),
                [.. transcript, .. proof.AsSpan(0, HybridSigningKey.PublicKeySize)],
                proof.AsSpan(HybridSigningKey.PublicKeySize),
                context);
        return isProven
            ? proof.AsMemory(0, HybridSigningKey.PublicKeySize)
            : throw new CryptographicException("The other side could not prove who it is.");
    }
}
