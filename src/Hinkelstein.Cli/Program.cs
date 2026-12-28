using Hinkelstein.Cli.Browser;
using Hinkelstein.Cli.Running;
using Hinkelstein.Core.Shell;

namespace Hinkelstein.Cli;

internal static class Program
{
    private const int Failed = 1;
    private const int WrongUsage = 2;

    public static async Task<int> Main(string[] args)
    {
        try
        {
            return args switch
            {
                ["get", .. var rest] => await GetCommand.RunAsync(new Arguments(rest)),
                ["jwt", .. var rest] => await TokenCommand.RunAsync(new Arguments(rest)),
                ["run", .. var rest] => await RunCommand.RunAsync(new Arguments(rest)),
                ["browser", "install"] => BrowserRegistration.Install(),
                ["browser", "remove"] => BrowserRegistration.Remove(),
                ["pkcs11"] => PrintLibraryPath(),
                _ when NativeHost.IsCalledByBrowser(args) => await NativeHost.RunAsync(),
                ["help" or "--help" or "-h"] or [] => Help(),
                _ => throw new UsageException($"hink does not know '{args[0]}'."),
            };
        }
        catch (UsageException exception)
        {
            await Console.Error.WriteLineAsync($"{exception.Message} Try 'hink help'.");
            return WrongUsage;
        }
        catch (ShellException exception)
        {
            await Console.Error.WriteLineAsync(Explain(exception));
            return Failed;
        }
        catch (Exception exception) when (exception is TimeoutException or IOException)
        {
            await Console.Error.WriteLineAsync("Hinkelstein is not running, or it does not answer programs. Start it, or check its settings.");
            return Failed;
        }
    }

    private static string Explain(ShellException exception) => exception.Problem switch
    {
        ShellProblem.Refused => "Refused.",
        ShellProblem.NotFound => $"There is no '{exception.Detail}'. Write database/title or database/title/field.",
        ShellProblem.Ambiguous => $"Several entries are called '{exception.Detail}'. Rename one of them.",
        ShellProblem.UseOnly => $"'{exception.Detail}' may be used but not handed out. Try 'hink jwt'.",
        ShellProblem.NotAKey => $"This entry cannot sign: {exception.Detail}",
        ShellProblem.Unreadable => "Hinkelstein did not accept the request. Ask for at most 10 secrets and keep texts short.",
        ShellProblem.NoVault => "There is no vault on this computer yet.",
        _ => "Hinkelstein did not understand this. Do app and hink have the same version?",
    };

    private static int PrintLibraryPath()
    {
        Console.WriteLine(Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "hinkelstein-pkcs11.dll" : "hinkelstein-pkcs11.so"));
        return 0;
    }

    private static int Help()
    {
        Console.WriteLine("""
            hink asks the running Hinkelstein app. You allow each call there with your YubiKey.

              hink get dev/api                         print a secret into a pipe or variable
              hink get dev/api/username --show         print it on the screen
              hink jwt --key dev/signer --aud my-api   sign a token that expires after 5 minutes
              hink run --file key=dev/signer -- app --key "{key}"
                                                       hand over a file that exists only in memory
              hink run --env API_KEY=dev/api -- app    hand over an environment variable (less safe)
              hink browser install                     connect the browser extension
              hink browser remove                      disconnect it
              hink pkcs11                              print the path of the library that lets other programs sign

            jwt options: --iss --sub --aud --kid --alg --lifetime <seconds> --claims '{"scope":"read"}'
            Fields: username password website notes certificate public-key private-key
            """);
        return 0;
    }
}
