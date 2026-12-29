namespace Hinkelstein.Core.Passwords;

// Everything a user can write into an entry.
public record EntryDraft
{
    public EntryKind Kind { get; init; }

    public string Title { get; init; } = string.Empty;

    public string Group { get; init; } = string.Empty;

    public string UserName { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public string Website { get; init; } = string.Empty;

    public string Notes { get; init; } = string.Empty;

    // PEM text, or base64 for PFX files, whose password then sits in Password.
    public string Certificate { get; init; } = string.Empty;

    public string PublicKey { get; init; } = string.Empty;

    public string PrivateKey { get; init; } = string.Empty;

    public Passkey? Passkey { get; init; }

    // Hinkelstein signs with the private key but never shows it or hands it out.
    public bool UseOnly { get; init; }
}
