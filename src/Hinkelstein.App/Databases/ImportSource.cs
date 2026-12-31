using Hinkelstein.Core.Importing;

namespace Hinkelstein.App.Databases;

// Farewell says what to do with the old passwords once they are in the vault.
internal sealed record ImportSource(string Name, IReadOnlyList<ImportCandidate> Candidates, IReadOnlyList<SkippedItem> Unsupported, string Farewell);
