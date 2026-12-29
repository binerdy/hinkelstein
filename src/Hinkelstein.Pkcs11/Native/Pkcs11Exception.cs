namespace Hinkelstein.Pkcs11.Native;

internal sealed class Pkcs11Exception : Exception
{
    public Pkcs11Exception()
    {
    }

    public Pkcs11Exception(string message)
        : base(message)
    {
    }

    public Pkcs11Exception(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public Pkcs11Exception(ReturnValue reason)
        : base(reason.ToString()) => this.Reason = reason;

    public Pkcs11Exception(ReturnValue reason, Exception innerException)
        : base(reason.ToString(), innerException) => this.Reason = reason;

    public ReturnValue Reason { get; } = ReturnValue.GeneralError;
}
