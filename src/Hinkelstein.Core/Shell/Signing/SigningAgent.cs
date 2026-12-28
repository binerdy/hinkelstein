using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Shell.Signing;

// Signs for programs that load our PKCS#11 library. One YubiKey touch covers one run of one program, within limits.
public sealed class SigningAgent(ISigningApproval approval, string name = SigningAgent.DefaultName) : IAsyncDisposable
{
    public const string DefaultName = "hinkelstein-signing";

    private const int MostSignatures = 20;

    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan GreetingPatience = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource stop = new();
    private Task running = Task.CompletedTask;

    public void Start() => this.running = this.AcceptAsync();

    public async ValueTask DisposeAsync()
    {
        await this.stop.CancelAsync().ConfigureAwait(false);
        await this.running.ConfigureAwait(false);
        this.stop.Dispose();
    }

    private static async Task<T> ReadAsync<T>(NamedPipeServerStream pipe, JsonTypeInfo<T> type, CancellationToken cancellation) =>
        JsonSerializer.Deserialize(await ShellPipe.ReadAsync(pipe, cancellation).ConfigureAwait(false), type) ?? throw new InvalidDataException("The message is empty.");

    private static Task WriteAsync<T>(NamedPipeServerStream pipe, T message, JsonTypeInfo<T> type, CancellationToken cancellation) =>
        ShellPipe.WriteAsync(pipe, JsonSerializer.SerializeToUtf8Bytes(message, type), cancellation);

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
                catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException or OperationCanceledException)
                {
                    // The program ended, spoke nonsense, took too long or the app is closing.
                }
            }
        }
    }

    private async Task TalkAsync(NamedPipeServerStream pipe)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(this.stop.Token);
        patience.CancelAfter(GreetingPatience);
        var greeting = await ReadAsync(pipe, SigningJson.Default.SigningGreeting, patience.Token).ConfigureAwait(false);
        if (!await approval.OpenAsync(greeting.Purpose, vault => this.SignAsync(pipe, vault), this.stop.Token).ConfigureAwait(false))
        {
            await WriteAsync(pipe, new SigningOffer(null), SigningJson.Default.SigningOffer, this.stop.Token).ConfigureAwait(false);
        }
    }

    private async Task SignAsync(NamedPipeServerStream pipe, OpenVault vault)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(this.stop.Token);
        patience.CancelAfter(Patience);
        var identities = SigningIdentity.AllIn(vault);
        await WriteAsync(pipe, new SigningOffer([.. identities.Select(identity => identity.Offer)]), SigningJson.Default.SigningOffer, patience.Token).ConfigureAwait(false);
        try
        {
            await this.AnswerAsync(pipe, identities, patience.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or JsonException or OperationCanceledException)
        {
            // This is how it always ends: the program is done, or its time is up.
        }
    }

    private async Task AnswerAsync(NamedPipeServerStream pipe, IReadOnlyList<SigningIdentity> identities, CancellationToken cancellation)
    {
        var allowed = new HashSet<string>();
        for (var signatures = 0; signatures < MostSignatures; signatures++)
        {
            var request = await ReadAsync(pipe, SigningJson.Default.SignatureRequest, cancellation).ConfigureAwait(false);
            var identity = identities.FirstOrDefault(candidate => candidate.Offer.Id == request.Key);
            var signature = identity is not null && await this.MayUseAsync(identity, allowed, cancellation).ConfigureAwait(false) ? identity.TrySign(request) : null;
            if (signature is not null)
            {
                identity!.Database.NoteUse(identity.Offer.Id, UseKind.UsedToSign);
            }

            await WriteAsync(pipe, new SignatureAnswer(signature), SigningJson.Default.SignatureAnswer, cancellation).ConfigureAwait(false);
        }
    }

    private async Task<bool> MayUseAsync(SigningIdentity identity, HashSet<string> allowed, CancellationToken cancellation)
    {
        if (!allowed.Contains(identity.Offer.Id) && await approval.AllowAsync(identity.Offer.Title, cancellation).ConfigureAwait(false))
        {
            allowed.Add(identity.Offer.Id);
        }

        return allowed.Contains(identity.Offer.Id);
    }
}
