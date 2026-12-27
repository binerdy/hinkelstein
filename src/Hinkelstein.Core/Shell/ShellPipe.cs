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
}
