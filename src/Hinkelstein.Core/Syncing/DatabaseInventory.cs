namespace Hinkelstein.Core.Syncing;

// Gaps are changes that arrived without their content, for example because someone in between left it out.
internal sealed record DatabaseInventory(
    string Database,
    IReadOnlyDictionary<string, int> Logs,
    IReadOnlyList<string> Files,
    IReadOnlyDictionary<string, IReadOnlyList<int>> Gaps);
