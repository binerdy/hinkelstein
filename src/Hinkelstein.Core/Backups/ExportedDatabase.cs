namespace Hinkelstein.Core.Backups;

internal sealed record ExportedDatabase(string Id, string Owner, Dictionary<string, byte[]> Keys);
