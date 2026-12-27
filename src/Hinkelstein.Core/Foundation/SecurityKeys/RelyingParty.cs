namespace Hinkelstein.Core.Foundation.SecurityKeys;

public static class RelyingParty
{
    // Never a domain anyone can own. Salts are also passed raw, which browsers never do, so no website can ask a YubiKey for our secret.
    public const string Id = "hinkelstein.internal";
    public const string Name = "Hinkelstein";
}
