using Android.Hardware.Usb;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

namespace Hinkelstein.Android.SecurityKeys;

internal sealed class UsbConnection : IKeyConnection
{
    private const int ReportSize = 64;
    private const int WriteTimeout = 3000;
    private const int ReadTimeout = 250;

    private readonly UsbDeviceConnection connection;
    private readonly UsbInterface key;
    private readonly UsbEndpoint input;
    private readonly UsbEndpoint output;
    private readonly HidTransport transport;

    public UsbConnection(UsbDeviceConnection connection, UsbInterface key, string? firmware)
    {
        this.connection = connection;
        this.key = key;
        var (first, second) = (key.GetEndpoint(0)!, key.GetEndpoint(1)!);
        (this.input, this.output) = first.Direction == UsbAddressing.In ? (first, second) : (second, first);
        this.transport = new HidTransport(this.WriteAsync, this.ReadAsync, firmware);
    }

    public ICtapTransport Transport => this.transport;

    public Task OpenAsync(CancellationToken cancellation) =>
        this.connection.ClaimInterface(this.key, force: true)
            ? this.transport.OpenAsync(cancellation)
            : throw new CtapException("Another program uses the security key.");

    public void Dispose()
    {
        this.connection.ReleaseInterface(this.key);
        this.connection.Close();
    }

    private async Task WriteAsync(ReadOnlyMemory<byte> report)
    {
        if (await this.connection.BulkTransferAsync(this.output, report.ToArray(), report.Length, WriteTimeout) != report.Length)
        {
            throw new SecurityKeyException(SecurityKeyProblem.TakenAway);
        }
    }

    // Android cannot tell a pulled key from a silent one, but a working key sends a sign of life every 100 ms.
    private async Task<byte[]> ReadAsync(CancellationToken cancellation)
    {
        const int MostSilence = 20;
        var report = new byte[ReportSize];
        for (var silence = 0; silence < MostSilence; silence++)
        {
            cancellation.ThrowIfCancellationRequested();
            if (await this.connection.BulkTransferAsync(this.input, report, report.Length, ReadTimeout) == ReportSize)
            {
                return report;
            }
        }

        throw new SecurityKeyException(SecurityKeyProblem.TakenAway);
    }
}
