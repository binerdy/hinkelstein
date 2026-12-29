using System.Buffers.Text;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using AndroidX.Credentials.Provider;
using Hinkelstein.Android.Filling;
using Hinkelstein.Core.Passkeys;

namespace Hinkelstein.Android.Passkeys;

// Finds out who wants a passkey, in the words that websites expect.
[SupportedOSPlatform("android34.0")]
internal static class AskingApp
{
    // Null if an app claims to be a browser and is not a known one.
    public static PasskeyPage? Describe(CallingAppInfo? caller, byte[]? clientDataHash)
    {
        if (caller is null)
        {
            return null;
        }

        // With a hash of its own choice, an app could pose as any website, so only browsers may bring one.
        if (!caller.IsOriginPopulated)
        {
            return NameOf(caller) is { } name ? new PasskeyPage(name) : null;
        }

        try
        {
            ReadOnlyMemory<byte>? hash = clientDataHash is null ? null : clientDataHash;
            return caller.GetOrigin(KnownBrowsers.List) is { } origin ? new PasskeyPage(origin.TrimEnd('/')) { ClientDataHash = hash } : null;
        }
        catch (Java.Lang.IllegalStateException)
        {
            return null;
        }
    }

    private static string? NameOf(CallingAppInfo caller) =>
        caller.SigningInfo.GetApkContentsSigners() is [{ } signer, ..] && signer.ToByteArray() is { } certificate
            ? $"android:apk-key-hash:{Base64Url.EncodeToString(SHA256.HashData(certificate))}"
            : null;
}
