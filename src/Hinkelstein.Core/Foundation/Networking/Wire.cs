using System.Buffers.Binary;

namespace Hinkelstein.Core.Foundation.Networking;

internal sealed class Wire(Stream stream) : IAsyncDisposable
{
    public async Task WriteAsync(ReadOnlyMemory<byte> frame, CancellationToken cancellation)
    {
        var header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(header, frame.Length);
        await stream.WriteAsync(header, cancellation).ConfigureAwait(false);
        await stream.WriteAsync(frame, cancellation).ConfigureAwait(false);
        await stream.FlushAsync(cancellation).ConfigureAwait(false);
    }

    public async Task<byte[]> ReadAsync(int largest, CancellationToken cancellation)
    {
        var header = new byte[sizeof(int)];
        await stream.ReadExactlyAsync(header, cancellation).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadInt32BigEndian(header);
        if (length < 0 || length > largest)
        {
            throw new InvalidDataException("The other side sent a frame of an impossible size.");
        }

        var frame = new byte[length];
        await stream.ReadExactlyAsync(frame, cancellation).ConfigureAwait(false);
        return frame;
    }

    public ValueTask DisposeAsync() => stream.DisposeAsync();
}
