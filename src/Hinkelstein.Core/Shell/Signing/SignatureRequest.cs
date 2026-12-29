namespace Hinkelstein.Core.Shell.Signing;

// Data is a hash, except for Ed25519, which signs the whole message and leaves Hash empty.
public sealed record SignatureRequest(string Key, SignatureScheme Scheme, string Hash, ReadOnlyMemory<byte> Data);
