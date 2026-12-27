using Hinkelstein.Core.Keys;
using Hinkelstein.Core.Sharing;

namespace Hinkelstein.Core.Syncing;

// What a device tells a linked device at the start: what it has, so the other side can send only what is missing.
internal sealed record SyncGreeting(
    string AppVersion,
    string DeviceName,
    IReadOnlyList<DatabaseInventory> Databases,
    IReadOnlyList<Invitation> Invitations,
    VaultLock? VaultLock);
