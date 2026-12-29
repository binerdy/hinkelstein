using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Importing;

internal static class BitwardenPasskey
{
    private const string EncodedId = "b64.";

    // Null if a website would no longer accept it from here.
    public static Passkey? Read(JsonElement credential)
    {
        var site = Text(credential, "rpId");
        var user = Text(credential, "userHandle");

        // Websites take a counter that falls back to zero for a stolen copy.
        if (Text(credential, "counter") is not ("0" or "") || IdOf(Text(credential, "credentialId")) is not { } id || site.Length == 0 || !Base64Url.IsValid(user))
        {
            return null;
        }

        try
        {
            using var key = ECDsa.Create();
            key.ImportPkcs8PrivateKey(Base64Url.DecodeFromChars(Text(credential, "keyValue")), out _);
            var isUsable = key.ExportParameters(includePrivateParameters: false).Curve.Oid.Value == ECCurve.NamedCurves.nistP256.Oid.Value;
            return isUsable ? new Passkey(id, site, user, Text(credential, "userName"), key.ExportPkcs8PrivateKeyPem()) : null;
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return null;
        }
    }

    private static string? IdOf(string credentialId)
    {
        if (credentialId.StartsWith(EncodedId, StringComparison.Ordinal))
        {
            return credentialId[EncodedId.Length..];
        }

        return Guid.TryParse(credentialId, out var id) ? Base64Url.EncodeToString(id.ToByteArray(bigEndian: true)) : null;
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : string.Empty;
}
