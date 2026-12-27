namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

public interface ICtapTransport
{
    // Sends one CTAP2 command with its CBOR and returns status and CBOR of the answer.
    Task<byte[]> ExchangeAsync(ReadOnlyMemory<byte> command, CancellationToken cancellation);
}
