namespace Hinkelstein.Core.Passwords;

public enum EntryKind
{
    Login,
    Note,
    Certificate,
    KeyPair,

    // The key itself is the password of the entry, which older versions can show too.
    RecoveryKey,
}
