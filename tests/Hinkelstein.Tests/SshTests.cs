using System.Diagnostics;
using System.Text;
using Hinkelstein.Core.Foundation.Ssh;
using Hinkelstein.Core.Passwords;
using Hinkelstein.Core.Shell.Ssh;
using Hinkelstein.Core.Vaults;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

// Runs the real OpenSSH programs against our agent.
public sealed class SshTests
{
    private static readonly byte[] Key = [4, 5, 6];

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
        var approval = new AlwaysYes(obelix);
        await using var agent = new SshAgent(approval, name);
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
        Assert.Equal([new SshPurpose("server", IsLogin: false, "file")], approval.Asked);
        Assert.Equal(UseKind.UsedToSign, Assert.Single(obelix.Open.Databases.All[0].UsesOf(obelix.Open.Databases.All[0].Entries[0].Id)).Kind);
    }

    [Theory]
    [InlineData("publickey")]
    [InlineData("publickey-hostbound-v00@openssh.com")]
    public void Signing_in_is_recognised_with_the_name_of_the_user(string method) =>
        Assert.Equal(new SshPurpose("server", IsLogin: true, "root"), SshPurpose.Read(Login(method, Key), Key, "server"));

    [Fact]
    public void Nothing_but_SSH_gets_a_signature()
    {
        Assert.Null(SshPurpose.Read(Encoding.UTF8.GetBytes("eyJhbGciOiJFZERTQSJ9.eyJhdWQiOiJyb21lIn0"), Key, "server"));
        Assert.Null(SshPurpose.Read(Login("password", Key), Key, "server"));
        Assert.Null(SshPurpose.Read(Login("publickey", [9]), Key, "server"));
        Assert.Null(SshPurpose.Read((byte[])[.. Login("publickey", Key), 0], Key, "server"));
        Assert.Null(SshPurpose.Read(Login("publickey", Key).AsMemory()[..^1], Key, "server"));
        Assert.Null(SshPurpose.Read(Encoding.UTF8.GetBytes("SSHSIG and more"), Key, "server"));
        Assert.Null(SshPurpose.Read(ReadOnlyMemory<byte>.Empty, Key, "server"));
    }

    private static byte[] Login(string method, byte[] key)
    {
        var request = new SshWriter().Bytes([1, 2, 3]).Byte(50).Text("root").Text("ssh-connection").Text(method).Byte(1).Text("ssh-ed25519").Bytes(key);
        return (method.Contains("hostbound", StringComparison.Ordinal) ? request.Bytes([7]) : request).ToArray();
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
        public List<SshPurpose> Asked { get; } = [];

        public Task<bool> AllowAsync(SshPurpose purpose, CancellationToken cancellation)
        {
            this.Asked.Add(purpose);
            return Task.FromResult(true);
        }

        public async Task<bool> OpenAsync(Func<OpenVault, Task> conversation, CancellationToken cancellation)
        {
            await conversation(person.Open);
            return true;
        }
    }
}
