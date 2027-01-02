using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.SecurityKeys;

namespace Hinkelstein.Tests.Support;

internal sealed class FakeYubiKey : ISecurityKey
{
    private readonly Dictionary<string, byte[]> credentials = [];

    public string? Firmware { get; set; } = "5.2.7";

    public int Touches { get; private set; }

    public bool IsMissing { get; set; }

    public Task<ReadOnlyMemory<byte>> CreateCredentialAsync(
        string userName, IReadOnlyList<ReadOnlyMemory<byte>> alreadyEnrolled, CancellationToken cancellation)
    {
        this.Touches++;
        if (alreadyEnrolled.Any(credential => this.credentials.ContainsKey(Convert.ToHexString(credential.Span))))
        {
            throw new SecurityKeyException(SecurityKeyProblem.AlreadyEnrolled);
        }

        var credential = RandomNumberGenerator.GetBytes(48);
        this.credentials[Convert.ToHexString(credential)] = RandomNumberGenerator.GetBytes(32);
        return Task.FromResult<ReadOnlyMemory<byte>>(credential);
    }

    public Task<SecurityKeySecret> DeriveSecretAsync(
        IReadOnlyList<ReadOnlyMemory<byte>> credentials, ReadOnlyMemory<byte> salt, CancellationToken cancellation)
    {
        if (this.IsMissing)
        {
            throw new SecurityKeyException(SecurityKeyProblem.Cancelled);
        }

        this.Touches++;
        foreach (var credential in credentials)
        {
            if (this.credentials.TryGetValue(Convert.ToHexString(credential.Span), out var secret))
            {
                return Task.FromResult(new SecurityKeySecret(credential, SecretBytes.CopyOf(HMACSHA256.HashData(secret, salt.Span)), this.Firmware));
            }
        }

        throw new SecurityKeyException(SecurityKeyProblem.NotEnrolled);
    }
}
