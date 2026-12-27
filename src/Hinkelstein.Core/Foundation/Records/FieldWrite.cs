namespace Hinkelstein.Core.Foundation.Records;

// Replaces lists the versions the author had seen, which tells a correction from a conflict.
internal sealed record FieldWrite(string? Value, IReadOnlyList<Stamp> Replaces);
