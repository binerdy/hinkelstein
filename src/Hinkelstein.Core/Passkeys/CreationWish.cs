namespace Hinkelstein.Core.Passkeys;

// What a website asks for when it wants a new passkey: PublicKeyCredentialCreationOptionsJSON of WebAuthn.
internal sealed record CreationWish(
    string? Challenge,
    CreationWish.Website? Rp,
    CreationWish.Account? User,
    IReadOnlyList<CreationWish.Kind>? PubKeyCredParams,
    IReadOnlyList<KnownPasskey>? ExcludeCredentials,
    PasskeyExtensions? Extensions)
{
    internal sealed record Website(string? Id, string? Name);

    internal sealed record Account(string? Id, string? Name, string? DisplayName);

    internal sealed record Kind(string? Type, long Alg);
}
