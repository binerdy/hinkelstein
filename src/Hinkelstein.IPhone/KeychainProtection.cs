using System.Security.Cryptography;
using Hinkelstein.Core.Vaults;
using Security;

namespace Hinkelstein.IPhone;

// The key stays on this iPhone: it is in no backup and never moves to another device.
internal sealed class KeychainProtection : StoredKeyProtection
{
    private const string Name = "hinkelstein-device";

    protected override byte[] LoadKey()
    {
        using var question = Describe();
        using var known = SecKeyChain.QueryAsData(question, wantPersistentReference: false, out var status);
        return status switch
        {
            SecStatusCode.Success when known is not null => known.ToArray(),
            SecStatusCode.ItemNotFound => CreateKey(),
            _ => throw new CryptographicException($"The keychain does not answer: {status}."),
        };
    }

    private static byte[] CreateKey()
    {
        var key = RandomNumberGenerator.GetBytes(KeySize);
        using var record = Describe();
        record.ValueData = NSData.FromArray(key);
        record.Accessible = SecAccessible.AfterFirstUnlockThisDeviceOnly;
        var status = SecKeyChain.Add(record);
        return status == SecStatusCode.Success ? key : throw new CryptographicException($"The keychain takes no key: {status}.");
    }

    private static SecRecord Describe() => new(SecKind.GenericPassword) { Service = Name, Account = Name };
}
