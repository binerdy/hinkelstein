using Hinkelstein.Core.Shell.Tokens;

namespace Hinkelstein.Core.Shell;

public sealed record TokenRequest(string Purpose, string Reference, TokenContent Content) : ShellRequest(Purpose);
