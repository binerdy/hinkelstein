namespace Hinkelstein.Core.Passwords;

public sealed record EntryUse(string Entry, UseKind Kind, DateTimeOffset At, string Person, string PersonName);
