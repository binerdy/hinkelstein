using System.Diagnostics;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Shell.Ssh;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

// Runs the real OpenSSH programs against our agent.
public sealed class SshTests
{
    private static readonly string OpenSsh = Path.Combine(Environment.SystemDirectory, "OpenSSH");

    [Theory]
    [InlineData(KeyPairKind.Ed25519)]
    [InlineData(KeyPairKind.P256)]
    [InlineData(KeyPairKind.Rsa4096)]
    public async Task OpenSSH_signs_with_a_key_that_stays_in_the_vault(KeyPairKind kind)
    {
        Assert.SkipUnless(File.Exists(Path.Combine(OpenSsh, "ssh-keygen.exe")), "OpenSSH for Windows is not installed.");
        using var obelix = await TestPerson.WithNewVault("Obelix");
        var pair = KeyPair.Create(kind);
        obelix.Open.Databases.Create("dev").Add(new EntryDraft { Kind = EntryKind.KeyPair, Title = "server", PrivateKey = pair.PrivateKey, UseOnly = true });
        var name = $"hinkelstein-test-{Guid.NewGuid():N}";
        await using var agent = new SshAgent(new AlwaysYes(obelix), name);
        agent.Start();
        var folder = Directory.CreateDirectory(Path.Combine(obelix.Place.Folder, "ssh")).FullName;
        await File.WriteAllTextAsync(Path.Combine(folder, "id.pub"), KeyPair.PrintForSsh(pair.PrivateKey), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(folder, "message"), "hello", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(folder, "allowed"), $"obelix {KeyPair.PrintForSsh(pair.PrivateKey)}\n", TestContext.Current.CancellationToken);

        var listed = await Run("ssh-add.exe", "-L", name, folder);
        var signed = await Run("ssh-keygen.exe", "-Y sign -f id.pub -n file message", name, folder);
        var verified = await Run("ssh-keygen.exe", "-Y verify -f allowed -I obelix -n file -s message.sig", name, folder, "hello");

        Assert.Contains(KeyPair.PrintForSsh(pair.PrivateKey), listed.Output, StringComparison.Ordinal);
        Assert.True(signed.ExitCode == 0, signed.Output);
        Assert.True(verified.ExitCode == 0, verified.Output);
        Assert.Equal(UseKind.UsedToSign, Assert.Single(obelix.Open.Databases.All[0].UsesOf(obelix.Open.Databases.All[0].Entries[0].Id)).Kind);
    }

    private static async Task<Outcome> Run(string program, string arguments, string agent, string folder, string input = "")
    {
        var start = new ProcessStartInfo(Path.Combine(OpenSsh, program), arguments)
        {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["SSH_AUTH_SOCK"] = $@"\\.\pipe\{agent}";
        using var process = Process.Start(start)!;
        await process.StandardInput.WriteAsync(input);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var errors = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        return new Outcome(process.ExitCode, await output + await errors);
    }

    private sealed record Outcome(int ExitCode, string Output);

    private sealed class AlwaysYes(TestPerson person) : ISshApproval
    {
        public Task<IReadOnlyList<SshIdentity>> OpenAsync(CancellationToken cancellation) => Task.FromResult(SshIdentity.AllIn(person.Open));

        public Task NoteUseAsync(SshIdentity identity, CancellationToken cancellation)
        {
            person.Open.Databases.Find(identity.Database)!.NoteUse(identity.Entry, UseKind.UsedToSign);
            return Task.CompletedTask;
        }
    }
}
