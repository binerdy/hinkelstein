using System.Buffers.Text;
using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;
using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Passkeys;

// The part of an authenticator that WebAuthn describes, with ES256, the one algorithm every website knows.
internal static class PasskeySigner
{
    public const long Es256 = -7;

    private const int IdSize = 32;
    private const string Type = "public-key";
    private const string Attachment = "platform";

    [Flags]
    private enum Facts
    {
        UserPresent = 0x01,
        UserVerified = 0x04,
        MayBeCopied = 0x08,
        IsCopied = 0x10,
        HasKey = 0x40,
    }

    // The PIN and the touch of the YubiKey stand behind every use, and backups and other devices hold copies.
    private static Facts Always => Facts.UserPresent | Facts.UserVerified | Facts.MayBeCopied | Facts.IsCopied;

    public static (Passkey Passkey, string Answer) Create(PasskeyPage page, string site, string challenge, string user, string userName, PasskeyExtensions? wish)
    {
        var id = RandomNumberGenerator.GetBytes(IdSize);
        var key = PrivateKey.CreateP256();
        var publicKey = key.ExportPublic();
        byte[] facts = [.. Describe(site, Always | Facts.HasKey), .. new byte[16], 0, IdSize, .. id, .. EncodeKey(publicKey)];
        var (clientData, _) = Describe(page, "webauthn.create", challenge);
        var printedId = Base64Url.EncodeToString(id);
        var passkey = new Passkey(printedId, site, user, userName, key.PrintPrivate())
        {
            Secret = wish?.Prf is null ? null : PasskeySecret.Create(),
            App = page.IsWebsite ? null : page.Origin,
        };
        var answer = new PasskeyAnswer(
            printedId,
            printedId,
            Type,
            Attachment,
            new PasskeyAnswer.Content(clientData, Base64Url.EncodeToString(facts))
            {
                AttestationObject = Base64Url.EncodeToString(Attest(facts)),
                Transports = ["internal", "hybrid"],
                PublicKey = Base64Url.EncodeToString(publicKey),
                PublicKeyAlgorithm = Es256,
            },
            new PasskeyAnswer.Extensions(new PasskeyAnswer.Properties(Rk: true), wish?.Prf is null ? null : new PasskeyAnswer.Secrets(Enabled: true, KeysFor(page, passkey, wish))));
        return (passkey, Print(answer));
    }

    public static string SignIn(PasskeyPage page, Passkey passkey, string challenge, PasskeyExtensions? wish)
    {
        var facts = Describe(passkey.Site, Always);
        var (clientData, hash) = Describe(page, "webauthn.get", challenge);
        var signature = PrivateKey.Read(passkey.PrivateKey).Sign("SHA256withECDSA", [.. facts, .. hash]);
        return Print(new PasskeyAnswer(
            passkey.Id,
            passkey.Id,
            Type,
            Attachment,
            new PasskeyAnswer.Content(clientData, Base64Url.EncodeToString(facts))
            {
                Signature = Base64Url.EncodeToString(signature),
                UserHandle = passkey.User,
            },
            new PasskeyAnswer.Extensions(null, KeysFor(page, passkey, wish) is { } keys ? new PasskeyAnswer.Secrets(null, keys) : null)));
    }

    // An app can claim to belong to any website, and no server checks what it does with a key. So only the app that made the passkey gets it.
    private static PasskeyAnswer.Keys? KeysFor(PasskeyPage page, Passkey passkey, PasskeyExtensions? wish) =>
        passkey.Secret is { } secret && wish?.InputFor(passkey.Id) is { } input && (page.IsWebsite || passkey.App == page.Origin)
            ? PasskeySecret.Derive(secret, input)
            : null;

    // A counter would run apart on several devices, so it stays at zero, which means there is none.
    private static byte[] Describe(string site, Facts facts) =>
        [.. SHA256.HashData(Encoding.UTF8.GetBytes(site)), (byte)facts, .. new byte[sizeof(uint)]];

    private static (string Printed, byte[] Hash) Describe(PasskeyPage page, string type, string challenge)
    {
        var clientData = JsonSerializer.SerializeToUtf8Bytes(new ClientData(type, challenge, page.Origin, CrossOrigin: false), PasskeysJson.Default.ClientData);
        return (Base64Url.EncodeToString(clientData), page.ClientDataHash?.ToArray() ?? SHA256.HashData(clientData));
    }

    // Without a statement of the maker, the website learns nothing about who keeps the passkey.
    private static byte[] Attest(byte[] facts)
    {
        var writer = new CborWriter(CborConformanceMode.Ctap2Canonical);
        writer.WriteStartMap(3);
        writer.WriteTextString("fmt");
        writer.WriteTextString("none");
        writer.WriteTextString("attStmt");
        writer.WriteStartMap(0);
        writer.WriteEndMap();
        writer.WriteTextString("authData");
        writer.WriteByteString(facts);
        writer.WriteEndMap();
        return writer.Encode();
    }

    private static byte[] EncodeKey(byte[] publicKey)
    {
        using var curve = ECDsa.Create();
        curve.ImportSubjectPublicKeyInfo(publicKey, out _);
        var writer = new CborWriter(CborConformanceMode.Ctap2Canonical);
        CoseKey.Write(writer, curve.ExportParameters(includePrivateParameters: false), (int)Es256);
        return writer.Encode();
    }

    private static string Print(PasskeyAnswer answer) => JsonSerializer.Serialize(answer, PasskeysJson.Default.PasskeyAnswer);
}
