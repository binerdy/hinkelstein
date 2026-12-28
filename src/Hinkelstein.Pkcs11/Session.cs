using Hinkelstein.Pkcs11.Signing;

namespace Hinkelstein.Pkcs11;

internal sealed class Session(bool canWrite)
{
    public bool CanWrite => canWrite;

    public Queue<uint>? Search { get; set; }

    public SigningOperation? Operation { get; set; }
}
