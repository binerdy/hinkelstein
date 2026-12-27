namespace Hinkelstein.Core.Shell;

public sealed record SecretRequest(string Purpose, IReadOnlyList<string> References) : ShellRequest(Purpose);
