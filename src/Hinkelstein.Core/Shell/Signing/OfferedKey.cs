namespace Hinkelstein.Core.Shell.Signing;

// The public key as SubjectPublicKeyInfo and the certificates in DER, the key's own first.
public sealed record OfferedKey(string Id, string Title, ReadOnlyMemory<byte> PublicKey, IReadOnlyList<ReadOnlyMemory<byte>> Certificates);
