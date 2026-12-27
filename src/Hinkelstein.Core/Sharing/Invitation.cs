using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;
using Hinkelstein.Core.Foundation.Storage;

namespace Hinkelstein.Core.Sharing;

// The keys of a shared database, readable only by the invited person and signed by the owner.
internal sealed record Invitation(
    string Database,
    string Recipient,
    Certificate Owner,
    ReadOnlyMemory<byte> SealedKeys,
    ReadOnlyMemory<byte> Signature)
{
    private const string Context = "invitation";

    public bool IsValid =>
        this.Owner.IsValid
        && HybridSigningKey.Verify(
            this.Owner.PersonKey.Span, Statement(this.Database, this.Recipient, this.SealedKeys.Span), this.Signature.Span, Context);

    public static Invitation Create(string database, KeyChain keys, Certificate recipient, PersonIdentity owner, Certificate ownerCertificate)
    {
        var exported = JsonSerializer.SerializeToUtf8Bytes(keys.Export(), CoreJson.Default.DictionaryStringByteArray);
        var sealedKeys = HybridEncryptionKey.Seal(recipient.PersonEncryptionKey.Span, exported, KeysContext(database, recipient.Person));
        CryptographicOperations.ZeroMemory(exported);
        return new Invitation(
            database,
            recipient.Person,
            ownerCertificate,
            sealedKeys,
            owner.Signing.Sign(Statement(database, recipient.Person, sealedKeys), Context));
    }

    public Dictionary<string, byte[]> OpenKeys(PersonIdentity recipient)
    {
        using var exported = recipient.Encryption.Open(this.SealedKeys.Span, KeysContext(this.Database, this.Recipient));
        return JsonSerializer.Deserialize(exported.Span, CoreJson.Default.DictionaryStringByteArray)!;
    }

    private static string KeysContext(string database, string recipient) => $"invitation|{database}|{recipient}";

    private static byte[] Statement(string database, string recipient, ReadOnlySpan<byte> sealedKeys) =>
        [.. Encoding.UTF8.GetBytes($"{database}\n{recipient}\n"), .. sealedKeys];
}
