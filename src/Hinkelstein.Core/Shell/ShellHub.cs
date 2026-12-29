using System.IO.Pipes;
using System.Text.Json;

namespace Hinkelstein.Core.Shell;

// Runs in the app and passes on what hink and the browser ask for.
public sealed class ShellHub : IAsyncDisposable
{
    private readonly string name;
    private readonly Func<ShellRequest, CancellationToken, Task<ShellAnswer>> answer;
    private readonly CancellationTokenSource stop = new();
    private readonly SemaphoreSlim oneAtATime = new(1);
    private Task running = Task.CompletedTask;

    public ShellHub(Func<ShellRequest, CancellationToken, Task<ShellAnswer>> answer, string name = ShellPipe.DefaultName)
    {
        this.answer = answer;
        this.name = name;
    }

    public void Start() => this.running = this.AcceptAsync();

    public async ValueTask DisposeAsync()
    {
        await this.stop.CancelAsync().ConfigureAwait(false);
        await this.running.ConfigureAwait(false);
        this.stop.Dispose();
        this.oneAtATime.Dispose();
    }

    private async Task AcceptAsync()
    {
        var conversations = new List<Task>();
        var next = ShellPipe.Listen(this.name);
        while (!this.stop.IsCancellationRequested)
        {
            var pipe = next;
            try
            {
                await pipe.WaitForConnectionAsync(this.stop.Token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is OperationCanceledException or IOException)
            {
                next = ShellPipe.Listen(this.name);
                await pipe.DisposeAsync().ConfigureAwait(false);
                continue;
            }

            next = ShellPipe.Listen(this.name);
            conversations.RemoveAll(conversation => conversation.IsCompleted);
            conversations.Add(this.TalkAsync(pipe));
        }

        await next.DisposeAsync().ConfigureAwait(false);
        await Task.WhenAll(conversations).ConfigureAwait(false);
    }

    private async Task TalkAsync(NamedPipeServerStream pipe)
    {
        await using (pipe.ConfigureAwait(false))
        {
            try
            {
                var message = await ShellPipe.ReadAsync(pipe, this.stop.Token).ConfigureAwait(false);
                var reply = await this.AnswerAsync(message).ConfigureAwait(false);
                await ShellPipe.WriteAsync(pipe, JsonSerializer.SerializeToUtf8Bytes(reply, ShellJson.Default.ShellAnswer), this.stop.Token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or InvalidDataException or OperationCanceledException)
            {
                // The asking program is gone or the app is closing; either way nobody waits for an answer.
            }
        }
    }

    // Two dialogs at once would invite the user to confirm the wrong one.
    private async Task<ShellAnswer> AnswerAsync(byte[] message)
    {
        await this.oneAtATime.WaitAsync(this.stop.Token).ConfigureAwait(false);
        try
        {
            var request = JsonSerializer.Deserialize(message, ShellJson.Default.ShellRequest);
            return request is null
                ? ShellAnswer.Failed(ShellProblem.Unreadable)
                : await this.answer(request, this.stop.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return ShellAnswer.Failed(ShellProblem.Unreadable);
        }
        finally
        {
            this.oneAtATime.Release();
        }
    }
}
