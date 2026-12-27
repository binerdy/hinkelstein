namespace Hinkelstein.Core.Shell.Tokens;

// Claims are extra JSON properties, for example {"scope":"read"}.
public sealed record TokenContent
{
    public string? Issuer { get; init; }

    public string? Subject { get; init; }

    public string? Audience { get; init; }

    public string? KeyId { get; init; }

    public string? Algorithm { get; init; }

    public int LifetimeSeconds { get; init; } = 300;

    public string? Claims { get; init; }
}
