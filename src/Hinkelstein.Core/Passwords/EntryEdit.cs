namespace Hinkelstein.Core.Passwords;

public sealed record EntryEdit(string Field, string? Value, DateTimeOffset At, string Person, string PersonName);
