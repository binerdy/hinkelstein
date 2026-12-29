namespace Hinkelstein.App.Settings;

public sealed record AppSettings
{
    public string? Language { get; init; }

    public AppTheme Theme { get; init; }

    public int LockAfterMinutes { get; init; } = 1;

    public bool IsRecoveryCodeMissing { get; init; }

    public string? BackupFolder { get; init; }

    public string? BackupFolderName { get; init; }

    public bool AnswersPrograms { get; init; } = true;

    public bool AnswersSsh { get; init; } = true;

    public bool AnswersSigning { get; init; } = true;

    public bool LooksForUpdates { get; init; } = true;

    public DateTimeOffset? LookedForUpdatesAt { get; init; }

    public string? NewestVersion { get; init; }
}
