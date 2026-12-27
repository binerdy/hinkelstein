using Hinkelstein.Core.Passwords;

namespace Hinkelstein.Core.Importing;

public sealed record ImportedEntry(EntryDraft Draft, IReadOnlyList<ImportedFile> Files);
