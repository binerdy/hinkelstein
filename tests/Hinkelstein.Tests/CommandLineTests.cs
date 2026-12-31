using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Hinkelstein.Cli;
using Hinkelstein.Cli.Browser;
using Hinkelstein.Cli.Running;
using Hinkelstein.Core.Shell;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

public sealed class CommandLineTests
{
    private const string Secret = "-----BEGIN KEY-----\nböar\n-----END KEY-----\n";

    private static readonly string Hink = Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "hink.exe" : "hink");

    [Fact]
    public async Task A_program_reads_the_one_time_file_like_any_other_file_and_only_once()
    {
        await using var file = new OneTimeFile(Secret);

        Assert.Equal(Secret, await File.ReadAllTextAsync(file.Path, TestContext.Current.CancellationToken));
        await Task.Delay(200, TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<IOException>(() => File.ReadAllTextAsync(file.Path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void A_program_in_the_current_folder_is_not_mistaken_for_an_installed_one()
    {
        var installed = Directory.CreateTempSubdirectory("hinkelstein").FullName;
        var name = OperatingSystem.IsWindows() ? "git.exe" : "git";
        File.WriteAllText(Path.Combine(installed, name), string.Empty);

        Assert.Equal(Path.Combine(installed, name), RunCommand.FindProgram("git", string.Join(Path.PathSeparator, ".", installed)));
        Assert.Throws<UsageException>(() => RunCommand.FindProgram("git", string.Join(Path.PathSeparator, ".", "bin")));
        Assert.Equal(Path.GetFullPath("tool"), RunCommand.FindProgram("./tool", installed));
        Directory.Delete(installed, recursive: true);
    }

    [Fact]
    public async Task A_started_program_gets_files_and_variables_but_no_secret_arguments()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Uses PowerShell 7, because .NET Framework programs refuse to open pipes.");
        var output = Path.GetTempFileName();
        var script = $"[IO.File]::WriteAllText('{output}', [IO.File]::ReadAllText('{{key}}') + $env:API_KEY + [Environment]::CommandLine)";

        var exitCode = await RunCommand.StartAsync(
            ["pwsh.exe", "-NoProfile", "-Command", script],
            [(Handover.Parse("key=dev/signer"), Secret)],
            [(Handover.Parse("API_KEY=dev/api"), "from-environment")]);

        var written = await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken);
        File.Delete(output);
        Assert.Equal(0, exitCode);
        Assert.StartsWith(Secret + "from-environment", written, StringComparison.Ordinal);
        Assert.DoesNotContain("BEGIN KEY", written[Secret.Length..], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("get")]
    [InlineData("get dev/api --unknown")]
    [InlineData("jwt --iss me")]
    [InlineData("jwt --key dev/signer --lifetime soon")]
    [InlineData("run --file key=dev/api app")]
    [InlineData("run -- app")]
    [InlineData("nonsense")]
    public async Task Mistakes_are_explained_without_asking_the_app(string arguments)
    {
        var (exitCode, _, errors) = await Run(arguments.Split(' '), []);
        Assert.Equal(2, exitCode);
        Assert.Contains("hink help", Encoding.UTF8.GetString(errors), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_browser_gets_a_login_through_hink()
    {
        Assert.SkipWhen(Process.GetProcessesByName("Hinkelstein").Length > 0, "The request would reach the Hinkelstein that is running on this computer.");
        await using var hub = new ShellHub((request, _) => Task.FromResult(request is WebsiteRequest { Page: "https://mail.example" }
            ? ShellAnswer.Of("obelix", "wild-böar")
            : ShellAnswer.Failed(ShellProblem.NotFound)));
        hub.Start();
        var question = Encoding.UTF8.GetBytes("""{"page":"https://mail.example"}""");
        var size = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(size, question.Length);

        var (exitCode, output, _) = await Run([$"chrome-extension://{BrowserRegistration.ChromiumId}/"], [.. size, .. question]);

        Assert.Equal(0, exitCode);
        Assert.Equal(output.Length - 4, BinaryPrimitives.ReadInt32LittleEndian(output));
        using var answer = JsonDocument.Parse(output.AsMemory(4));
        Assert.Equal(("obelix", "wild-böar"), (answer.RootElement.GetProperty("userName").GetString(), answer.RootElement.GetProperty("password").GetString()));
    }

    [Fact]
    public void The_extension_has_the_identity_that_hink_accepts()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repository.Folder, "src", "browser", "manifest.json")));
        var hash = System.Security.Cryptography.SHA256.HashData(Convert.FromBase64String(manifest.RootElement.GetProperty("key").GetString()!));
        var id = string.Concat(hash.Take(16).SelectMany(value => new[] { (char)('a' + (value >> 4)), (char)('a' + (value & 15)) }));

        Assert.Equal(BrowserRegistration.ChromiumId, id);
        Assert.Equal(BrowserRegistration.FirefoxId, manifest.RootElement.GetProperty("browser_specific_settings").GetProperty("gecko").GetProperty("id").GetString());
    }

    private static async Task<(int ExitCode, byte[] Output, byte[] Errors)> Run(string[] arguments, byte[] input)
    {
        var start = new ProcessStartInfo(Hink, arguments) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using var process = Process.Start(start)!;
        await process.StandardInput.BaseStream.WriteAsync(input);
        process.StandardInput.Close();
        using var output = new MemoryStream();
        using var errors = new MemoryStream();
        await Task.WhenAll(process.StandardOutput.BaseStream.CopyToAsync(output), process.StandardError.BaseStream.CopyToAsync(errors));
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
        return (process.ExitCode, output.ToArray(), errors.ToArray());
    }
}
