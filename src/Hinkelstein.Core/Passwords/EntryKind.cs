namespace Hinkelstein.Core.Passwords;

public enum EntryKind
{
    Login,
    Note,
    Certificate,
    KeyPair,

    // These two keep their key as the password of the entry, which older versions can show too.
    RecoveryKey,
    ApiKey,
}
