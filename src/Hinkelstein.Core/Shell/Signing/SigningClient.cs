using System.IO.Pipes;
using System.Text.Json;

namespace Hinkelstein.Core.Shell.Signing;

// The program's side: one connection for as long as the program runs.
public sealed class SigningClient : IDisposable
{
    private const int ConnectTimeout = 2000;

    private readonly NamedPipeClientStream pipe;

    private SigningClient(NamedPipeClientStream pipe, IReadOnlyList<OfferedKey> keys)
    {
        this.pipe = pipe;
        this.Keys = keys;
    }

    public IReadOnlyList<OfferedKey> Keys { get; }

    // Throws TimeoutException if the app is not running. Null means that the user refused.
    public static async Task<SigningClient?> OpenAsync(string purpose, string name, CancellationToken cancellation)
    {
        var pipe = ShellPipe.Connect(name);
        try
        {
            await pipe.ConnectAsync(ConnectTimeout, cancellation).ConfigureAwait(false);
            await ShellPipe.WriteAsync(pipe, JsonSerializer.SerializeToUtf8Bytes(new SigningGreeting(purpose), SigningJson.Default.SigningGreeting), cancellation).ConfigureAwait(false);
            var offer = JsonSerializer.Deserialize(await ShellPipe.ReadAsync(pipe, cancellation).ConfigureAwait(false), SigningJson.Default.SigningOffer);
            if (offer?.Keys is { } keys)
            {
                return new SigningClient(pipe, keys);
            }
        }
        catch
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        await pipe.DisposeAsync().ConfigureAwait(false);
        return null;
    }

    public async Task<ReadOnlyMemory<byte>?> SignAsync(SignatureRequest request, CancellationToken cancellation)
    {
        await ShellPipe.WriteAsync(this.pipe, JsonSerializer.SerializeToUtf8Bytes(request, SigningJson.Default.SignatureRequest), cancellation).ConfigureAwait(false);
        return JsonSerializer.Deserialize(await ShellPipe.ReadAsync(this.pipe, cancellation).ConfigureAwait(false), SigningJson.Default.SignatureAnswer)?.Signature;
    }

    public void Dispose() => this.pipe.Dispose();
}
