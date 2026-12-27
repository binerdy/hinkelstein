using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

// CTAP2 over USB: messages cut into reports of 64 bytes.
public sealed class HidTransport(Func<ReadOnlyMemory<byte>, Task> write, Func<CancellationToken, Task<byte[]>> read, string? firmware = null) : ICtapTransport
{
    private const int ReportSize = 64;
    private const int FirstHeader = 7;
    private const int NextHeader = 5;
    private const byte Init = 0x86;
    private const byte Cbor = 0x90;
    private const byte Cancel = 0x91;
    private const byte KeepAlive = 0xBB;
    private const byte Error = 0xBF;

    private uint channel = uint.MaxValue;

    public string? Firmware => firmware;

    public async Task OpenAsync(CancellationToken cancellation)
    {
        var nonce = RandomNumberGenerator.GetBytes(8);
        await this.WriteMessageAsync(Init, nonce).ConfigureAwait(false);
        var answer = await this.ReadMessageAsync(Init, cancellation).ConfigureAwait(false);
        while (!answer.AsSpan(0, nonce.Length).SequenceEqual(nonce))
        {
            answer = await this.ReadMessageAsync(Init, cancellation).ConfigureAwait(false);
        }

        this.channel = BinaryPrimitives.ReadUInt32BigEndian(answer.AsSpan(nonce.Length));
    }

    public async Task<byte[]> ExchangeAsync(ReadOnlyMemory<byte> command, CancellationToken cancellation)
    {
        await this.WriteMessageAsync(Cbor, command).ConfigureAwait(false);
        try
        {
            return await this.ReadMessageAsync(Cbor, cancellation).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Otherwise the key keeps blinking and waiting for a touch.
            await this.WriteMessageAsync(Cancel, default).ConfigureAwait(false);
            throw;
        }
    }

    private async Task WriteMessageAsync(byte command, ReadOnlyMemory<byte> message)
    {
        var report = new byte[ReportSize];
        BinaryPrimitives.WriteUInt32BigEndian(report, this.channel);
        report[4] = command;
        BinaryPrimitives.WriteUInt16BigEndian(report.AsSpan(5), (ushort)message.Length);
        var size = Math.Min(message.Length, ReportSize - FirstHeader);
        message.Span[..size].CopyTo(report.AsSpan(FirstHeader));
        await write(report).ConfigureAwait(false);

        var rest = message[size..];
        byte sequence = 0;
        while (rest.Length > 0)
        {
            report = new byte[ReportSize];
            BinaryPrimitives.WriteUInt32BigEndian(report, this.channel);
            report[4] = sequence++;
            size = Math.Min(rest.Length, ReportSize - NextHeader);
            rest.Span[..size].CopyTo(report.AsSpan(NextHeader));
            await write(report).ConfigureAwait(false);
            rest = rest[size..];
        }
    }

    private async Task<byte[]> ReadMessageAsync(byte expected, CancellationToken cancellation)
    {
        while (true)
        {
            var report = await this.ReadReportAsync(cancellation).ConfigureAwait(false);
            if (report[4] == KeepAlive)
            {
                continue;
            }

            if (report[4] == Error)
            {
                throw new CtapException($"The security key reported USB error 0x{report[FirstHeader]:X2}.");
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(report.AsSpan(5));
            List<byte> message = [.. report[FirstHeader..]];
            while (message.Count < length)
            {
                message.AddRange((await this.ReadReportAsync(cancellation).ConfigureAwait(false))[NextHeader..]);
            }

            if (report[4] == expected)
            {
                return [.. message.Take(length)];
            }
        }
    }

    private async Task<byte[]> ReadReportAsync(CancellationToken cancellation)
    {
        while (true)
        {
            var report = await read(cancellation).ConfigureAwait(false);
            if (BinaryPrimitives.ReadUInt32BigEndian(report) == this.channel)
            {
                return report;
            }
        }
    }
}
