using System.Buffers;
using Hinkelstein.Core.Shell.Signing;
using Hinkelstein.Pkcs11.Native;
using Hinkelstein.Pkcs11.Objects;
using Org.BouncyCastle.Crypto;

namespace Hinkelstein.Pkcs11.Signing;

// Collects what a program wants signed. Only the hash leaves the program, except with Ed25519.
internal sealed class SigningOperation(SigningKey key, Mechanism mechanism, HashKind? pssHash)
{
    private const int LargestMessage = 8 * 1024 * 1024;

    private readonly IDigest? digest = mechanism.Hash?.Create();
    private readonly ArrayBufferWriter<byte> message = new();

    public int SignatureLength => key.SignatureLength;

    public void Add(ReadOnlySpan<byte> part)
    {
        if (this.digest is not null)
        {
            this.digest.BlockUpdate(part);
        }
        else if (this.message.WrittenCount + part.Length <= LargestMessage)
        {
            this.message.Write(part);
        }
        else
        {
            throw new Pkcs11Exception(ReturnValue.DataInvalid);
        }
    }

    public SignatureRequest Finish()
    {
        if (this.digest is not null)
        {
            var hash = new byte[this.digest.GetDigestSize()];
            this.digest.DoFinal(hash);
            return this.Request(mechanism.Hash, hash);
        }

        var data = this.message.WrittenSpan.ToArray();
        return mechanism.Scheme switch
        {
            SignatureScheme.Ed25519 => this.Request(null, data),
            SignatureScheme.RsaPkcs1 when HashKind.Unwrap(data) is var (kind, hash) => this.Request(kind, hash),
            SignatureScheme.RsaPss when pssHash?.Length == data.Length => this.Request(pssHash, data),
            SignatureScheme.Ecdsa when HashKind.OfLength(data.Length) is { } kind => this.Request(kind, data),
            _ => throw new Pkcs11Exception(ReturnValue.DataInvalid),
        };
    }

    private SignatureRequest Request(HashKind? hash, byte[] data) => new(key.Id, mechanism.Scheme, hash?.Name ?? string.Empty, data);
}
