namespace Hinkelstein.Core.Backups;

public sealed record BackupFile(string Name, DateTimeOffset WrittenAt);
