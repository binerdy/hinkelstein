namespace Hinkelstein.Core.Vaults;

// Ties the identity of this device to the operating system account, so a copied folder is not a copied device.
public interface IDeviceProtection
{
    ReadOnlyMemory<byte> Protect(ReadOnlySpan<byte> plaintext);

    ReadOnlyMemory<byte> Unprotect(ReadOnlySpan<byte> ciphertext);
}
