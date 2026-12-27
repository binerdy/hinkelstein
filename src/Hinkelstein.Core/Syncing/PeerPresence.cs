namespace Hinkelstein.Core.Syncing;

internal sealed record PeerPresence(DateTimeOffset HeardAt, DateTimeOffset SyncedAt, long SyncedChanges);
