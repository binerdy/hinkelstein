using System.Buffers.Binary;
using System.Text.Json;
using Hinkelstein.Core.Shell;

namespace Hinkelstein.Cli.Browser;

// The browser starts hink and talks to it over standard input and output (native messaging).
internal static class NativeHost
{
    private const int LargestMessage = 64 * 1024;

    public static bool IsCalledByBrowser(string[] args) =>
        args is [var first, ..]
        && (first == $"chrome-extension://{BrowserRegistration.ChromiumId}/" || (args.Length > 1 && args[1] == BrowserRegistration.FirefoxId));

    public static async Task<int> RunAsync()
    {
        await using var input = Console.OpenStandardInput();
        await using var output = Console.OpenStandardOutput();
        var size = new byte[sizeof(int)];
        await input.ReadExactlyAsync(size);
        var length = BinaryPrimitives.ReadInt32LittleEndian(size);
        if (length is < 0 or > LargestMessage)
        {
            return 1;
        }

        var message = new byte[length];
        await input.ReadExactlyAsync(message);
        var answer = JsonSerializer.SerializeToUtf8Bytes(await AskAsync(message), BrowserJson.Default.BrowserAnswer);
        BinaryPrimitives.WriteInt32LittleEndian(size, answer.Length);
        await output.WriteAsync(size);
        await output.WriteAsync(answer);
        return 0;
    }

    private static async Task<BrowserAnswer> AskAsync(byte[] message)
    {
        try
        {
            var page = JsonSerializer.Deserialize(message, BrowserJson.Default.BrowserMessage)!.Page;
            var values = await ShellClient.AskAsync(new WebsiteRequest("browser extension", page), CancellationToken.None);
            return new BrowserAnswer(values[0], values[1], null);
        }
        catch (ShellException exception)
        {
            return new BrowserAnswer(null, null, exception.Problem.ToString());
        }
        catch (Exception exception) when (exception is TimeoutException or IOException or JsonException)
        {
            return new BrowserAnswer(null, null, "NotRunning");
        }
    }
}
