namespace Hinkelstein.Core.Importing;

public enum ImportProblem
{
    UnknownFormat,
    WrongPassword,
    Encrypted,
    NoPasswordStore,
    AgePasswordStore,
    NoGnuPG,
}
