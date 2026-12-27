namespace Hinkelstein.Core.Backups;

internal sealed record ArchiveIndex(int Format, string Vault, DateTimeOffset CreatedAt, IReadOnlyDictionary<string, string> Hashes);
