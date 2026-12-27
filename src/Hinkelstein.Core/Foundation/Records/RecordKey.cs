namespace Hinkelstein.Core.Foundation.Records;

// The kind belongs to the key: otherwise a harmless kind could occupy the id of a record that decides over access.
internal readonly record struct RecordKey(string Kind, string Id);
