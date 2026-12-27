namespace Hinkelstein.Core.Vaults;

public sealed class WrongRecoveryCodeException : Exception
{
    public WrongRecoveryCodeException()
    {
    }

    public WrongRecoveryCodeException(string message)
        : base(message)
    {
    }

    public WrongRecoveryCodeException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
