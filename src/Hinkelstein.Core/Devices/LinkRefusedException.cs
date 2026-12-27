namespace Hinkelstein.Core.Devices;

public sealed class LinkRefusedException : Exception
{
    public LinkRefusedException()
    {
    }

    public LinkRefusedException(string message)
        : base(message)
    {
    }

    public LinkRefusedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
