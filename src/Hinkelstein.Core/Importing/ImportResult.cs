namespace Hinkelstein.Core.Importing;

// Unsupported tells the user what to look after before deleting the old password manager.
public sealed record ImportResult(IReadOnlyList<ImportedEntry> Entries, IReadOnlyList<SkippedItem> Unsupported);
