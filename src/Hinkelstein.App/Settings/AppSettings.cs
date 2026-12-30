namespace Hinkelstein.App.Settings;

public sealed record AppSettings
{
    public string? Language { get; init; }

    public AppTheme Theme { get; init; }

    public int LockAfterMinutes { get; init; } = 1;

    public bool IsRecoveryCodeMissing { get; init; }

    public string? BackupFolder { get; init; }

    public string? BackupFolderName { get; init; }

    // When the folder last held everything, not when a file was last written.
    public DateTimeOffset? BackedUpAt { get; init; }

    public string? TransferFolder { get; init; }

    public string? TransferFolderName { get; init; }

    public bool AnswersPrograms { get; init; } = true;

    public bool AnswersSsh { get; init; } = true;

    public bool AnswersSigning { get; init; } = true;

    public bool LooksForUpdates { get; init; } = true;

    public DateTimeOffset? LookedForUpdatesAt { get; init; }

    public string? NewestVersion { get; init; }

    public DateTimeOffset? LookedForTunnelAt { get; init; }

    public string? NewestTunnel { get; init; }
}
