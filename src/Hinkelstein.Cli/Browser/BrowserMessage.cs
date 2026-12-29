namespace Hinkelstein.Cli.Browser;

internal sealed record BrowserMessage(string Page, string? Passkey = null, string? Options = null);
