namespace Hinkelstein.App.Foundation;

public sealed record PickedFile(string Name, ReadOnlyMemory<byte> Content);
