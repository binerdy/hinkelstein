namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

public interface ICtapTransport
{
    // What the connection itself tells about the firmware; older keys do not mention it over FIDO2.
    string? Firmware { get; }

    // Sends one CTAP2 command with its CBOR and returns status and CBOR of the answer.
    Task<byte[]> ExchangeAsync(ReadOnlyMemory<byte> command, CancellationToken cancellation);
}
