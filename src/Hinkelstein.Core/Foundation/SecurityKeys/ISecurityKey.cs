namespace Hinkelstein.Core.Foundation.SecurityKeys;

public interface ISecurityKey
{
    // Both calls ask the user for PIN and touch; there is no weaker way.
    Task<ReadOnlyMemory<byte>> CreateCredentialAsync(string userName, IReadOnlyList<ReadOnlyMemory<byte>> alreadyEnrolled, CancellationToken cancellation);

    Task<SecurityKeySecret> DeriveSecretAsync(IReadOnlyList<ReadOnlyMemory<byte>> credentials, ReadOnlyMemory<byte> salt, CancellationToken cancellation);
}
