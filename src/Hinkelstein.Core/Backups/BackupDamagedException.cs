namespace Hinkelstein.Core.Backups;

public sealed class BackupDamagedException : Exception
{
    public BackupDamagedException()
    {
    }

    public BackupDamagedException(string message)
        : base(message)
    {
    }

    public BackupDamagedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
