namespace Hinkelstein.Core.Syncing;

internal sealed record DatabaseInventory(string Database, IReadOnlyDictionary<string, int> Logs, IReadOnlyList<string> Files);
