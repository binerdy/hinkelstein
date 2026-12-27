using Hinkelstein.Core.Foundation.Records;

namespace Hinkelstein.Core.Passwords;

public sealed record EntryConflict(string Field, IReadOnlyList<FieldVersion> Versions);
