using System.Buffers.Binary;
using System.IO.Pipes;
using Hinkelstein.Core.Foundation.Ssh;

namespace Hinkelstein.Core.Shell.Ssh;

// Speaks the agent protocol (draft-ietf-sshm-ssh-agent). One YubiKey touch covers one connection and one signature.
public sealed class SshAgent(ISshApproval approval, string name = SshAgent.DefaultName) : IAsyncDisposable
{
    public const string DefaultName = "hinkelstein-ssh-agent";

    private const byte Failure = 5;
    private const byte RequestIdentities = 11;
    private const byte Identities = 12;
    private const byte SignRequest = 13;
    private const byte Signature = 14;
    private const int LargestMessage = 256 * 1024;

    private readonly CancellationTokenSource stop = new();
    private Task running = Task.CompletedTask;

    public void Start() => this.running = this.AcceptAsync();

    public async ValueTask DisposeAsync()
    {
        await this.stop.CancelAsync().ConfigureAwait(false);
        await this.running.ConfigureAwait(false);
        this.stop.Dispose();
    }

    private static byte[] Describe(IReadOnlyList<SshIdentity> identities)
    {
        var writer = new SshWriter().Byte(Identities).Number((uint)identities.Count);
        foreach (var identity in identities)
        {
            writer.Bytes(identity.PublicKey.Span).Text(identity.Title);
        }

        return writer.ToArray();
    }

    private async Task AcceptAsync()
    {
        while (!this.stop.IsCancellationRequested)
        {
            var pipe = ShellPipe.Listen(name);
            await using (pipe.ConfigureAwait(false))
            {
                try
                {
                    await pipe.WaitForConnectionAsync(this.stop.Token).ConfigureAwait(false);
                    await this.TalkAsync(pipe).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is IOException or InvalidDataException or OperationCanceledException or OverflowException)
                {
                    // The SSH client hung up, spoke nonsense or the app is closing.
                }
            }
        }
    }

    private async Task TalkAsync(NamedPipeServerStream pipe)
    {
        IReadOnlyList<SshIdentity> identities = [];
        while (await this.ReadAsync(pipe).ConfigureAwait(false) is { } message)
        {
            var reader = new SshReader(message);
            switch (reader.Byte())
            {
                case RequestIdentities:
                    identities = await approval.OpenAsync(this.stop.Token).ConfigureAwait(false);
                    await this.WriteAsync(pipe, Describe(identities)).ConfigureAwait(false);
                    break;
                case SignRequest when identities.FirstOrDefault(identity => identity.PublicKey.Span.SequenceEqual(reader.Bytes().Span)) is { } identity:
                    var signature = identity.Sign(reader.Bytes().Span, reader.Number());
                    identities = [];
                    await approval.NoteUseAsync(identity, this.stop.Token).ConfigureAwait(false);
                    await this.WriteAsync(pipe, new SshWriter().Byte(Signature).Bytes(signature).ToArray()).ConfigureAwait(false);
                    break;
                default:
                    await this.WriteAsync(pipe, [Failure]).ConfigureAwait(false);
                    break;
            }
        }
    }

    private async Task<byte[]?> ReadAsync(NamedPipeServerStream pipe)
    {
        var size = new byte[sizeof(int)];
        if (await pipe.ReadAtLeastAsync(size, size.Length, throwOnEndOfStream: false, this.stop.Token).ConfigureAwait(false) < size.Length)
        {
            return null;
        }

        var length = BinaryPrimitives.ReadInt32BigEndian(size);
        if (length is < 1 or > LargestMessage)
        {
            throw new InvalidDataException("The SSH message is too large.");
        }

        var message = new byte[length];
        await pipe.ReadExactlyAsync(message, this.stop.Token).ConfigureAwait(false);
        return message;
    }

    private async Task WriteAsync(NamedPipeServerStream pipe, byte[] message)
    {
        await pipe.WriteAsync(new SshWriter().Bytes(message).ToArray(), this.stop.Token).ConfigureAwait(false);
        await pipe.FlushAsync(this.stop.Token).ConfigureAwait(false);
    }
}
