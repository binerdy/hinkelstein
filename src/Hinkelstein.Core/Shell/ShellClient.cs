using System.Text.Json;

namespace Hinkelstein.Core.Shell;

public static class ShellClient
{
    private const int ConnectTimeout = 2000;

    // Throws TimeoutException if the app is not running.
    public static async Task<IReadOnlyList<string>> AskAsync(ShellRequest request, CancellationToken cancellation, string name = ShellPipe.DefaultName)
    {
        var pipe = ShellPipe.Connect(name);
        await using (pipe.ConfigureAwait(false))
        {
            await pipe.ConnectAsync(ConnectTimeout, cancellation).ConfigureAwait(false);
            await ShellPipe.WriteAsync(pipe, JsonSerializer.SerializeToUtf8Bytes(request, ShellJson.Default.ShellRequest), cancellation).ConfigureAwait(false);
            var reply = await ShellPipe.ReadAsync(pipe, cancellation).ConfigureAwait(false);
            var answer = JsonSerializer.Deserialize(reply, ShellJson.Default.ShellAnswer)!;
            return answer.Problem == ShellProblem.None ? answer.Values : throw new ShellException(answer.Problem, answer.Detail);
        }
    }
}
