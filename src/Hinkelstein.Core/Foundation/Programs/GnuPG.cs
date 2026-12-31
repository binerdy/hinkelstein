using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Hinkelstein.Core.Foundation.Programs;

// The program decrypts and asks for the passphrase itself, so Hinkelstein never sees the key.
public sealed partial class GnuPG(string program, string? home = null)
{
    private const int NoSecretKey = 17;
    private const int CodeMask = 0xFFFF;

    // Apps on a Mac do not get the PATH of the shell, and Git keeps its gpg out of it on Windows.
    private static readonly string[] UsualFolders =
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GnuPG", "bin"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "GnuPG", "bin"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "usr", "bin"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Git", "usr", "bin"),
        "/opt/homebrew/bin",
        "/usr/local/bin",
        "/usr/local/MacGPG2/bin",
    ];

    internal static string? Program { get; } = ProgramFinder.Find("gpg", string.Join(Path.PathSeparator, UsualFolders.Prepend(ProgramFinder.SearchPath)));

    public static GnuPG? Find() => Program is null ? null : new GnuPG(Program);

    // Null if the content is not meant for any key here, or damaged.
    public async Task<byte[]?> DecryptAsync(ReadOnlyMemory<byte> content, CancellationToken cancellation)
    {
        using var process = this.Start("--quiet", "--status-fd", "2", "--decrypt");
        await using var registration = cancellation.Register(() => Stop(process));
        using var decrypted = new MemoryStream();
        var reading = process.StandardError.ReadToEndAsync(cancellation);
        await Task.WhenAll(
            reading,
            WriteAsync(process.StandardInput.BaseStream, content, cancellation),
            process.StandardOutput.BaseStream.CopyToAsync(decrypted, cancellation),
            process.WaitForExitAsync(cancellation)).ConfigureAwait(false);
        cancellation.ThrowIfCancellationRequested();
        var status = await reading.ConfigureAwait(false);
        if (process.ExitCode == 0 && status.Contains("[GNUPG:] DECRYPTION_OKAY", StringComparison.Ordinal))
        {
            return decrypted.ToArray();
        }

        return IsRefused(status) ? throw new GnuPGException(status) : null;
    }

    internal static bool IsRefused(string status) =>
        Failure().Matches(status).Any(failure => (long.Parse(failure.Groups[1].ValueSpan, CultureInfo.InvariantCulture) & CodeMask) != NoSecretKey);

    private static async Task WriteAsync(Stream input, ReadOnlyMemory<byte> content, CancellationToken cancellation)
    {
        try
        {
            await using (input.ConfigureAwait(false))
            {
                await input.WriteAsync(content, cancellation).ConfigureAwait(false);
            }
        }
        catch (IOException)
        {
            // It stopped reading early; its status says why.
        }
    }

    private static void Stop(Process process)
    {
        try
        {
            process.Kill();
        }
        catch (InvalidOperationException)
        {
            // It has ended already.
        }
    }

    [GeneratedRegex(@"^\[GNUPG:\] ERROR pkdecrypt_failed (\d{1,18})", RegexOptions.Multiline)]
    private static partial Regex Failure();

    private Process Start(params string[] arguments)
    {
        var start = new ProcessStartInfo(program)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        string[] place = home is null ? [] : ["--homedir", home];
        foreach (var argument in place.Append("--batch").Concat(arguments))
        {
            start.ArgumentList.Add(argument);
        }

        return Process.Start(start)!;
    }
}
