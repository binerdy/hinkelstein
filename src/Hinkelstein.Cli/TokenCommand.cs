using System.Globalization;
using Hinkelstein.Core.Shell;
using Hinkelstein.Core.Shell.Tokens;

namespace Hinkelstein.Cli;

internal static class TokenCommand
{
    public static async Task<int> RunAsync(Arguments arguments)
    {
        var purpose = $"hink jwt {arguments.Text}";
        var key = arguments.Take("--key") ?? throw new UsageException("Name the key: --key database/title.");
        var content = new TokenContent
        {
            Issuer = arguments.Take("--iss"),
            Subject = arguments.Take("--sub"),
            Audience = arguments.Take("--aud"),
            KeyId = arguments.Take("--kid"),
            Algorithm = arguments.Take("--alg"),
            Claims = arguments.Take("--claims"),
            LifetimeSeconds = ReadLifetime(arguments.Take("--lifetime")),
        };
        if (arguments.TakeRest() is [var extra, ..])
        {
            throw new UsageException($"hink does not know '{extra}' here.");
        }

        var values = await ShellClient.AskAsync(new TokenRequest(purpose, key, content), CancellationToken.None);
        Console.WriteLine(values[0]);
        return 0;
    }

    private static int ReadLifetime(string? text)
    {
        if (text is null)
        {
            return new TokenContent().LifetimeSeconds;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds > 0
            ? seconds
            : throw new UsageException("--lifetime takes seconds, up to 3600.");
    }
}
