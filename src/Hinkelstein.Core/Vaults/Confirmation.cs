namespace Hinkelstein.Core.Vaults;

// Destructive actions demand one of these, and only a touched YubiKey creates one. The compiler enforces the rule.
public sealed class Confirmation
{
    private int uses;

    internal Confirmation()
    {
    }

    internal void Use()
    {
        if (Interlocked.Increment(ref this.uses) > 1)
        {
            throw new InvalidOperationException("Every destructive action needs its own confirmation.");
        }
    }
}
