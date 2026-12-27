namespace Hinkelstein.Core.Foundation.SecurityKeys;

public enum SecurityKeyProblem
{
    Failed,
    Cancelled,
    AlreadyEnrolled,
    NotEnrolled,
    NotSupported,
    NoPinSet,
    WrongPin,
    PinBlocked,
}
