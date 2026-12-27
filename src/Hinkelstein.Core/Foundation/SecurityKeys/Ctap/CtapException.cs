namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

public sealed class CtapException : Exception
{
    public CtapException()
    {
    }

    public CtapException(string message)
        : base(message)
    {
    }

    public CtapException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public CtapException(byte status)
        : base($"The security key answered with status 0x{status:X2}.") => this.Status = status;

    public byte Status { get; }
}
