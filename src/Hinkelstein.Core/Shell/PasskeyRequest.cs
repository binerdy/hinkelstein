namespace Hinkelstein.Core.Shell;

// Options is what the page has handed to the browser, as JSON the way WebAuthn defines it.
public sealed record PasskeyRequest(string Purpose, string Page, bool IsNew, string Options) : ShellRequest(Purpose);
