using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

namespace Hinkelstein.Desktop.Linux;

// Reaches the YubiKey through /dev/hidraw*, which desktop Linux opens up for security keys.
internal sealed class HidrawConnector : ICtapConnector
{
    private const int ReportSize = 64;
    private static readonly TimeSpan LookAgain = TimeSpan.FromMilliseconds(500);

    // Usage page 0xF1D0 in a report descriptor marks a FIDO key.
    private static readonly byte[] FidoUsagePage = [0x06, 0xD0, 0xF1];

    public async Task<T> WithKeyAsync<T>(Func<ICtapTransport, Task<T>> work, CancellationToken cancellation)
    {
        if (!OperatingSystem.IsLinux())
        {
            throw new SecurityKeyException(SecurityKeyProblem.NotSupported);
        }

        string? path;
        while ((path = FindKey()) is null)
        {
            await Task.Delay(LookAgain, cancellation);
        }

        await using var device = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite, bufferSize: 0);
        var transport = new HidTransport(
            async report => await device.WriteAsync((byte[])[0, .. report.Span], CancellationToken.None),
            async stop =>
            {
                var report = new byte[ReportSize];
                await device.ReadExactlyAsync(report, stop).AsTask().WaitAsync(stop);
                return report;
            });
        await transport.OpenAsync(cancellation);
        return await work(transport);
    }

    private static string? FindKey() =>
        Directory.EnumerateDirectories("/sys/class/hidraw")
            .Where(device => File.ReadAllBytes(Path.Combine(device, "device", "report_descriptor")).AsSpan().StartsWith(FidoUsagePage))
            .Select(device => Path.Combine("/dev", Path.GetFileName(device)))
            .FirstOrDefault();
}
