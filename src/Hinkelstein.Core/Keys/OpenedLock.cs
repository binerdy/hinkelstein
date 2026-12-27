using Hinkelstein.Core.Foundation.Records;

namespace Hinkelstein.Core.Keys;

// Pending is a lock that another device changed at the same time. Its keys are already among these.
internal sealed record OpenedLock(KeyChain Keys, string Slot, string? Firmware, VaultLock? Pending = null);
