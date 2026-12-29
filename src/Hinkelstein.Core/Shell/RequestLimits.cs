namespace Hinkelstein.Core.Shell;

// A request the user cannot read at a glance could hide what it really wants.
public static class RequestLimits
{
    private const int MostSecrets = 10;
    private const int LongestText = 200;
    private const int LongestClaims = 1000;
    private const int LongestOptions = 50_000;

    public static bool Allow(ShellRequest request) => request switch
    {
        SecretRequest secrets => secrets.References.Count is > 0 and <= MostSecrets && secrets.References.All(IsShort),
        TokenRequest { Content: var content } token =>
            new[] { token.Reference, content.Issuer, content.Subject, content.Audience, content.KeyId, content.Algorithm }.All(IsShort)
            && (content.Claims?.Length ?? 0) <= LongestClaims,
        PasskeyRequest passkey => IsShort(passkey.Page) && passkey.Options?.Length <= LongestOptions,
        _ => true,
    };

    private static bool IsShort(string? text) => (text?.Length ?? 0) <= LongestText;
}
