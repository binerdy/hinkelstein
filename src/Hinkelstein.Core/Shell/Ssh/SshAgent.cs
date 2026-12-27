using System.Buffers.Binary;
using System.IO.Pipes;
using Hinkelstein.Core.Foundation.Ssh;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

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

    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(1);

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

    private static async Task<byte[]?> ReadAsync(NamedPipeServerStream pipe, CancellationToken cancellation)
    {
        var size = new byte[sizeof(int)];
        if (await pipe.ReadAtLeastAsync(size, size.Length, throwOnEndOfStream: false, cancellation).ConfigureAwait(false) < size.Length)
        {
            return null;
        }

        var length = BinaryPrimitives.ReadInt32BigEndian(size);
        if (length is < 1 or > LargestMessage)
        {
            throw new InvalidDataException("The SSH message is too large.");
        }

        var message = new byte[length];
        await pipe.ReadExactlyAsync(message, cancellation).ConfigureAwait(false);
        return message;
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
        while (await ReadAsync(pipe, this.stop.Token).ConfigureAwait(false) is { } message)
        {
            if (message[0] != RequestIdentities)
            {
                await this.WriteAsync(pipe, [Failure]).ConfigureAwait(false);
            }
            else if (!await approval.OpenAsync(vault => this.OfferAsync(pipe, vault), this.stop.Token).ConfigureAwait(false))
            {
                await this.WriteAsync(pipe, Describe([])).ConfigureAwait(false);
            }
        }
    }

    // Shows the public keys and waits for the client to pick one, which it does once the server has accepted it.
    private async Task OfferAsync(NamedPipeServerStream pipe, OpenVault vault)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(this.stop.Token);
        patience.CancelAfter(Patience);
        var identities = SshIdentity.AllIn(vault);
        await this.WriteAsync(pipe, Describe(identities)).ConfigureAwait(false);
        while (await ReadAsync(pipe, patience.Token).ConfigureAwait(false) is { } message)
        {
            var reader = new SshReader(message);
            switch (reader.Byte())
            {
                case RequestIdentities:
                    await this.WriteAsync(pipe, Describe(identities)).ConfigureAwait(false);
                    break;
                case SignRequest when reader.Bytes() is var key && identities.FirstOrDefault(identity => identity.PublicKey.Span.SequenceEqual(key.Span)) is { } identity:
                    await this.AnswerAsync(pipe, vault, identity, reader.Bytes(), reader.Number()).ConfigureAwait(false);
                    return;
                default:
                    await this.WriteAsync(pipe, [Failure]).ConfigureAwait(false);
                    break;
            }
        }
    }

    private async Task AnswerAsync(NamedPipeServerStream pipe, OpenVault vault, SshIdentity identity, ReadOnlyMemory<byte> data, uint flags)
    {
        var purpose = SshPurpose.Read(data, identity.PublicKey, identity.Title);
        if (purpose is null || !await approval.AllowAsync(purpose, this.stop.Token).ConfigureAwait(false))
        {
            await this.WriteAsync(pipe, [Failure]).ConfigureAwait(false);
            return;
        }

        var signature = identity.Sign(data.Span, flags);
        vault.Databases.Find(identity.Database)!.NoteUse(identity.Entry, UseKind.UsedToSign);
        await this.WriteAsync(pipe, new SshWriter().Byte(Signature).Bytes(signature).ToArray()).ConfigureAwait(false);
    }

    private async Task WriteAsync(NamedPipeServerStream pipe, byte[] message)
    {
        await pipe.WriteAsync(new SshWriter().Bytes(message).ToArray(), this.stop.Token).ConfigureAwait(false);
        await pipe.FlushAsync(this.stop.Token).ConfigureAwait(false);
    }
}
