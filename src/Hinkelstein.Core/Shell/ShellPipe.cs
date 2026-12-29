using System.Buffers.Binary;
using System.IO.Pipes;

namespace Hinkelstein.Core.Shell;

// Both ends belong to the same operating system account; everyone else is turned away by the system.
internal static class ShellPipe
{
    public const string DefaultName = "hinkelstein-shell";

    private const int LargestMessage = 16 * 1024 * 1024;

    public static NamedPipeServerStream Listen(string name) =>
        new(name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    public static NamedPipeClientStream Connect(string name) =>
        new(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    // The next pipe opens before the last one closes. In between, Linux would turn callers away.
    public static async Task ServeAsync(string name, Func<NamedPipeServerStream, Task> talk, CancellationToken cancellation)
    {
        var next = Listen(name);
        while (!cancellation.IsCancellationRequested)
        {
            var pipe = next;
            await using (pipe.ConfigureAwait(false))
            {
                var isConnected = await IsConnectedAsync(pipe, cancellation).ConfigureAwait(false);
                next = Listen(name);
                if (isConnected)
                {
                    await talk(pipe).ConfigureAwait(false);
                }
            }
        }

        await next.DisposeAsync().ConfigureAwait(false);
    }

    public static async Task WriteAsync(Stream pipe, ReadOnlyMemory<byte> message, CancellationToken cancellation)
    {
        var size = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(size, message.Length);
        await pipe.WriteAsync(size, cancellation).ConfigureAwait(false);
        await pipe.WriteAsync(message, cancellation).ConfigureAwait(false);
        await pipe.FlushAsync(cancellation).ConfigureAwait(false);
    }

    public static async Task<byte[]> ReadAsync(Stream pipe, CancellationToken cancellation)
    {
        var size = new byte[sizeof(int)];
        await pipe.ReadExactlyAsync(size, cancellation).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadInt32LittleEndian(size);
        if (length is < 0 or > LargestMessage)
        {
            throw new InvalidDataException("The message is too large.");
        }

        var message = new byte[length];
        await pipe.ReadExactlyAsync(message, cancellation).ConfigureAwait(false);
        return message;
    }

    private static async Task<bool> IsConnectedAsync(NamedPipeServerStream pipe, CancellationToken cancellation)
    {
        try
        {
            await pipe.WaitForConnectionAsync(cancellation).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException)
        {
            return false;
        }
    }
}
