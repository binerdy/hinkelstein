namespace Hinkelstein.Core.Passkeys;

public enum PasskeyProblem
{
    None,
    Refused,
    NotFound,
    AlreadyThere,
    NotSupported,
    NotAllowed,
}
