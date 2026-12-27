using Android.Security.Keystore;
using Hinkelstein.Core.Vaults;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;

namespace Hinkelstein.Android;

// The key never leaves the security hardware of the phone.
internal sealed class KeystoreProtection : IDeviceProtection
{
    private const string Store = "AndroidKeyStore";
    private const string Name = "hinkelstein-device";
    private const string Method = "AES/GCM/NoPadding";
    private const int KeyBits = 256;
    private const int NonceSize = 12;
    private const int TagBits = 128;

    public ReadOnlyMemory<byte> Protect(ReadOnlySpan<byte> plaintext)
    {
        using var cipher = Cipher.GetInstance(Method)!;
        cipher.Init(CipherMode.EncryptMode, LoadKey());
        return (byte[])[.. cipher.GetIV()!, .. cipher.DoFinal(plaintext.ToArray())!];
    }

    public ReadOnlyMemory<byte> Unprotect(ReadOnlySpan<byte> ciphertext)
    {
        using var cipher = Cipher.GetInstance(Method)!;
        using var nonce = new GCMParameterSpec(TagBits, ciphertext[..NonceSize].ToArray());
        cipher.Init(CipherMode.DecryptMode, LoadKey(), nonce);
        return cipher.DoFinal(ciphertext[NonceSize..].ToArray())!;
    }

    private static IKey LoadKey()
    {
        using var store = KeyStore.GetInstance(Store)!;
        store.Load(null);
        return store.GetKey(Name, null) ?? CreateKey();
    }

    private static ISecretKey CreateKey()
    {
        try
        {
            return CreateKey(inSeparateChip: true);
        }
        catch (StrongBoxUnavailableException)
        {
            return CreateKey(inSeparateChip: false);
        }
    }

    private static ISecretKey CreateKey(bool inSeparateChip)
    {
        using var generator = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, Store)!;
        using var rules = new KeyGenParameterSpec.Builder(Name, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetKeySize(KeyBits)
            .SetBlockModes(KeyProperties.BlockModeGcm)
            .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)
            .SetIsStrongBoxBacked(inSeparateChip)
            .Build();
        generator.Init(rules);
        return generator.GenerateKey()!;
    }
}
