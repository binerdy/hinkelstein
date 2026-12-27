namespace Hinkelstein.Core.Importing;

public sealed record ImportedFile(string Name, ReadOnlyMemory<byte> Content);
