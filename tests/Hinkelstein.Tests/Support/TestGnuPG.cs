using System.Diagnostics;
using System.Text;
using Hinkelstein.Core.Foundation.Programs;

namespace Hinkelstein.Tests.Support;

// The real gpg with a throwaway key in a folder of its own.
internal sealed class TestGnuPG : IAsyncDisposable
{
    private const string Me = "obelix@example.org";

    private readonly string folder = Directory.CreateTempSubdirectory("gpg").FullName;
    private readonly string home;

    private TestGnuPG()
    {
        // The gpg of Git for Windows takes only Unix paths for absolute ones.
        this.home = GnuPG.Program!.Contains(@"\usr\bin\", StringComparison.OrdinalIgnoreCase)
            ? $"/{char.ToLowerInvariant(this.folder[0])}{this.folder[2..].Replace('\\', '/')}"
            : this.folder;
        this.Gpg = new GnuPG(GnuPG.Program, this.home);
    }

    public GnuPG Gpg { get; }

    public static async Task<TestGnuPG> CreateAsync()
    {
        Assert.SkipUnless(GnuPG.Program is not null, "Needs gpg.");
        var gpg = new TestGnuPG();
        await gpg.RunAsync("gpg", [], "--batch", "--passphrase", string.Empty, "--quick-generate-key", Me, "default", "default", "never");
        return gpg;
    }

    public Task<byte[]> EncryptAsync(string text) => this.EncryptAsync(Encoding.UTF8.GetBytes(text));

    public Task<byte[]> EncryptAsync(byte[] content) => this.RunAsync("gpg", content, "--batch", "--trust-model", "always", "--recipient", Me, "--encrypt");

    public async Task WriteStoreAsync(string store, IReadOnlyDictionary<string, string> entries)
    {
        foreach (var (name, text) in entries)
        {
            var file = Path.Combine(store, name + ".gpg");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllBytesAsync(file, await this.EncryptAsync(text));
        }
    }

    public async ValueTask DisposeAsync()
    {
        await this.RunAsync("gpgconf", [], "--kill", "all");
        try
        {
            Directory.Delete(this.folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The agent of gpg lets go of its folder a moment later.
        }
    }

    private async Task<byte[]> RunAsync(string program, byte[] input, params string[] arguments)
    {
        var path = Path.Combine(Path.GetDirectoryName(GnuPG.Program)!, program + Path.GetExtension(GnuPG.Program));
        var start = new ProcessStartInfo(path) { RedirectStandardInput = true, RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in new[] { "--homedir", this.home }.Concat(arguments))
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        await process.StandardInput.BaseStream.WriteAsync(input);
        process.StandardInput.Close();
        using var output = new MemoryStream();
        await process.StandardOutput.BaseStream.CopyToAsync(output);
        await process.WaitForExitAsync();
        Assert.Equal(0, process.ExitCode);
        return output.ToArray();
    }
}
