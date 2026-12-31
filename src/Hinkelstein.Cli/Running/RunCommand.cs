using System.ComponentModel;
using System.Diagnostics;
using Hinkelstein.Core.Foundation.Programs;
using Hinkelstein.Core.Shell;

namespace Hinkelstein.Cli.Running;

// Secrets never become arguments, because every program on the computer can read those.
internal static class RunCommand
{
    private const int NotStarted = 127;

    public static async Task<int> RunAsync(Arguments arguments)
    {
        var files = arguments.TakeAll("--file").Select(Handover.Parse).ToList();
        var variables = arguments.TakeAll("--env").Select(Handover.Parse).ToList();
        if (arguments.TakeRest() is [var extra, ..])
        {
            throw new UsageException($"Put '--' before the program: hink run … -- {extra}");
        }

        if (arguments.Command.Count == 0 || files.Count + variables.Count == 0)
        {
            throw new UsageException("Name a secret and a program: hink run --file key=dev/signer -- app --key \"{key}\"");
        }

        IReadOnlyList<string> command = [FindProgram(arguments.Command[0]), .. arguments.Command.Skip(1)];
        var purpose = $"hink run {arguments.Text} -- {string.Join(' ', command)}";
        var values = await ShellClient.AskAsync(
            new SecretRequest(purpose, [.. files.Concat(variables).Select(handover => handover.Reference)]), CancellationToken.None);
        return await StartAsync(command, files.Zip(values), variables.Zip(values.Skip(files.Count)));
    }

    internal static async Task<int> StartAsync(
        IReadOnlyList<string> command, IEnumerable<(Handover Handover, string Value)> files, IEnumerable<(Handover Handover, string Value)> variables)
    {
        var offered = files.ToDictionary(file => $"{{{file.Handover.Name}}}", file => new OneTimeFile(file.Value));
        try
        {
            var start = new ProcessStartInfo(command[0]) { UseShellExecute = false };
            foreach (var argument in command.Skip(1))
            {
                start.ArgumentList.Add(offered.Aggregate(argument, (text, file) => text.Replace(file.Key, file.Value.Path, StringComparison.Ordinal)));
            }

            foreach (var (handover, value) in variables)
            {
                start.Environment[handover.Name] = value;
            }

            return await WaitAsync(start);
        }
        finally
        {
            foreach (var file in offered.Values)
            {
                await file.DisposeAsync();
            }
        }
    }

    internal static string FindProgram(string program, string? searchPath = null) =>
        ProgramFinder.Find(program, searchPath ?? ProgramFinder.SearchPath)
        ?? throw new UsageException($"'{program}' was not found. For a program in this folder write ./{program}.");

    private static async Task<int> WaitAsync(ProcessStartInfo start)
    {
        // Ctrl+C is for the program; hink stays to clean up after it.
        Console.CancelKeyPress += (_, pressed) => pressed.Cancel = true;
        try
        {
            using var process = Process.Start(start)!;
            await process.WaitForExitAsync();
            return process.ExitCode;
        }
        catch (Win32Exception exception)
        {
            await Console.Error.WriteLineAsync($"'{start.FileName}' could not be started: {exception.Message}");
            return NotStarted;
        }
    }
}
