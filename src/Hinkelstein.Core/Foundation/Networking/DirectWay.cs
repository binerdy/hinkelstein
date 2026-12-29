using System.Net.Sockets;

namespace Hinkelstein.Core.Foundation.Networking;

// A computer often has addresses that lead nowhere from outside, so all are tried at once.
internal static class DirectWay
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public static async Task<Stream> FindAsync(IReadOnlyList<string> addresses, int port, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(Timeout);
        var attempts = addresses.Select(address => ConnectAsync(address, port, timeout.Token)).ToList();
        Stream? first = null;
        await foreach (var attempt in Task.WhenEach(attempts).ConfigureAwait(false))
        {
            var stream = await attempt.ConfigureAwait(false);
            if (first is null && stream is not null)
            {
                first = stream;
                await timeout.CancelAsync().ConfigureAwait(false);
            }
            else if (stream is not null)
            {
                await stream.DisposeAsync().ConfigureAwait(false);
            }
        }

        return first ?? throw new IOException("There is no direct way.");
    }

    private static async Task<Stream?> ConnectAsync(string address, int port, CancellationToken cancellation)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(address, port, cancellation).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch (Exception exception) when (exception is SocketException or OperationCanceledException or ArgumentException)
        {
            socket.Dispose();
            return null;
        }
    }
}
