namespace Hinkelstein.Core.Foundation.Networking;

internal sealed record HandshakeResult(SecureChannel Channel, ReadOnlyMemory<byte> PeerKey);
