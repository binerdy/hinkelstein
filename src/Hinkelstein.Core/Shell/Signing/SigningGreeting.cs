namespace Hinkelstein.Core.Shell.Signing;

// Purpose is what the asking program says about itself. Show it as a claim, not as a fact.
public sealed record SigningGreeting(string Purpose);
