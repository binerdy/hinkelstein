namespace Hinkelstein.Core.Shell;

public sealed record WebsiteRequest(string Purpose, string Page) : ShellRequest(Purpose);
