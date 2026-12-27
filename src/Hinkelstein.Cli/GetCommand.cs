using Hinkelstein.Core.Shell;

namespace Hinkelstein.Cli;

internal static class GetCommand
{
    public static async Task<int> RunAsync(Arguments arguments)
    {
        var purpose = $"hink get {arguments.Text}";
        var mayShow = arguments.TakeFlag("--show");
        if (arguments.TakeRest() is not [var reference])
        {
            throw new UsageException("Name exactly one secret.");
        }

        if (!Console.IsOutputRedirected && !mayShow)
        {
            throw new UsageException("This would print the secret on the screen. Pipe it somewhere, or add --show.");
        }

        var values = await ShellClient.AskAsync(new SecretRequest(purpose, [reference]), CancellationToken.None);
        await Console.Out.WriteAsync(values[0]);
        return 0;
    }
}
