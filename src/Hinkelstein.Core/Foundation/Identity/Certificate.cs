using System.Text.Json.Serialization;
using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.Identity;

public sealed record Certificate(
    ReadOnlyMemory<byte> DeviceKey,
    ReadOnlyMemory<byte> PersonKey,
    ReadOnlyMemory<byte> PersonEncryptionKey,
    ReadOnlyMemory<byte> Signature)
{
    private const string Context = "device certificate";

    [JsonIgnore]
    public string Device => Fingerprint.Of(this.DeviceKey.Span);

    [JsonIgnore]
    public string Person => Fingerprint.Of(this.PersonKey.Span);

    [JsonIgnore]
    public bool IsValid => this.PersonEncryptionKey.Length == HybridEncryptionKey.PublicKeySize && HybridSigningKey.Verify(
        this.PersonKey.Span, Statement(this.DeviceKey, this.PersonEncryptionKey), this.Signature.Span, Context);

    internal static Certificate Issue(HybridSigningKey person, HybridEncryptionKey personEncryption, ReadOnlyMemory<byte> deviceKey) =>
        new(deviceKey, person.PublicKey, personEncryption.PublicKey, person.Sign(Statement(deviceKey, personEncryption.PublicKey), Context));

    private static byte[] Statement(ReadOnlyMemory<byte> deviceKey, ReadOnlyMemory<byte> encryptionKey) =>
        [.. deviceKey.Span, .. encryptionKey.Span];
}
