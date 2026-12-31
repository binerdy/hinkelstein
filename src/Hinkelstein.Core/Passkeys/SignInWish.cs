namespace Hinkelstein.Core.Passkeys;

// What a website asks for when somebody signs in: PublicKeyCredentialRequestOptionsJSON of WebAuthn.
internal sealed record SignInWish(string? Challenge, string? RpId, IReadOnlyList<KnownPasskey>? AllowCredentials, PasskeyExtensions? Extensions);
