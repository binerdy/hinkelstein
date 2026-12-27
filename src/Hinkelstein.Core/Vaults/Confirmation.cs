namespace Hinkelstein.Core.Vaults;

// Destructive actions demand one of these. Only a YubiKey creates one, or the recovery code once all YubiKeys are lost.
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
