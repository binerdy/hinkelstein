namespace Hinkelstein.Core.Foundation.Programs;

// The key is here, but the user cancelled or its passphrase was wrong.
public sealed class GnuPGException : Exception
{
    public GnuPGException()
    {
    }

    public GnuPGException(string message)
        : base(message)
    {
    }

    public GnuPGException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
