namespace Hinkelstein.App.Databases;

// Without an id it stands for a database that does not exist yet.
public sealed record ImportTarget(string Name, string? Id);
