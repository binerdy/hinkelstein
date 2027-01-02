namespace Hinkelstein.Core.Foundation.Records;

public sealed record FieldVersion(Stamp Stamp, string? Value, string Author)
{
    // There is more to this value than what was left in memory.
    public bool IsWithheld { get; init; }
}
