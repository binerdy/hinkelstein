using System.Text.Json;

namespace Hinkelstein.Core.Passwords;

// Signs in to one website without a password. Id and user belong to the website and are written in base64url, as in WebAuthn.
public sealed record Passkey(string Id, string Site, string User, string UserName, string PrivateKey)
{
    // Keys for apps that encrypt with this passkey come from here.
    public string? Secret { get; init; }

    // The app that made the passkey, if it was not a website.
    public string? App { get; init; }

    public Passkey WithoutSecrets() => this with { PrivateKey = string.Empty, Secret = null };

    public string Print() => JsonSerializer.Serialize(this, PasswordsJson.Default.Passkey);

    // Null if there is none, or one that only a newer version understands.
    internal static Passkey? Read(string? text)
    {
        try
        {
            var passkey = text is { Length: > 0 } ? JsonSerializer.Deserialize(text, PasswordsJson.Default.Passkey) : null;
            return passkey is { Id: not null, Site: not null, User: not null, UserName: not null, PrivateKey: not null } ? passkey : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
