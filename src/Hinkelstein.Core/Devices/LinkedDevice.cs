namespace Hinkelstein.Core.Devices;

public sealed record LinkedDevice(
    string Id,
    string ShortId,
    string Name,
    bool IsMine,
    string Person,
    string PersonName,
    IReadOnlyList<string>? Databases,
    DateTimeOffset? LastSeen,
    string AppVersion);
