namespace Hinkelstein.Core.Shell.Signing;

public sealed record SignatureAnswer(ReadOnlyMemory<byte>? Signature);
