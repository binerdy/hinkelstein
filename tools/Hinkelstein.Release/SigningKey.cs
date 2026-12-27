using System.Diagnostics;
using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Updates;
using Hinkelstein.Desktop.Windows;

namespace Hinkelstein.Release;

// Two keys that both need the same YubiKey. The files in the folder are useless without it.
internal sealed class SigningKey(string folder, ReadOnlyMemory<byte> credential, ReadOnlyMemory<byte> salt)
{
    private const string SshName = "ssh";
    private const string HybridName = "hybrid";
    private const string Namespace = "hinkelstein-release";

    private static readonly WindowsSecurityKey YubiKey = new(NativeMethods.GetForegroundWindow);

    private string SshPath => Path.Combine(folder, SshName);

    public static SigningKey Load(string folder)
    {
        var parts = File.ReadAllText(Path.Combine(folder, HybridName)).Trim().Split(' ');
        return new SigningKey(folder, Convert.FromBase64String(parts[0]), Convert.FromBase64String(parts[1]));
    }

    public static async Task CreateAsync(string folder, string signersFile)
    {
        Directory.CreateDirectory(folder);
        await RunSshKeygenAsync(
            ["-t", "ed25519-sk", "-O", "verify-required", "-O", $"application=ssh:{Namespace}", "-C", Namespace, "-N", string.Empty, "-f", Path.Combine(folder, SshName)]);

        await Console.Out.WriteLineAsync("Now the key that also holds against quantum computers. Windows asks for your YubiKey twice.");
        var salt = RandomNumberGenerator.GetBytes(32);
        var credential = await YubiKey.CreateCredentialAsync("Hinkelstein release", [], CancellationToken.None);
        var key = new SigningKey(folder, credential, salt);
        using var secret = await key.DeriveAsync();
        await File.WriteAllTextAsync(Path.Combine(folder, HybridName), $"{Convert.ToBase64String(credential.Span)} {Convert.ToBase64String(salt)}\n");

        var sshPublicKey = (await File.ReadAllTextAsync($"{key.SshPath}.pub")).Split(' ')[1];
        await File.AppendAllTextAsync(signersFile, $"{sshPublicKey} {Convert.ToBase64String(ReleaseSigner.PublicKeyOf(secret.Secret.Span))}\n");
        await Console.Out.WriteLineAsync($"Done. Commit {signersFile}, so the apps know this key.");
    }

    public async Task<string> SignWithSshAsync(string path)
    {
        File.Delete($"{path}.sig");
        await RunSshKeygenAsync(["-Y", "sign", "-f", this.SshPath, "-n", Namespace, path]);
        return await File.ReadAllTextAsync($"{path}.sig");
    }

    public async Task<byte[]> SignHybridAsync(byte[] manifest)
    {
        using var secret = await this.DeriveAsync();
        return ReleaseSigner.Sign(manifest, secret.Secret.Span);
    }

    private static async Task RunSshKeygenAsync(IEnumerable<string> arguments)
    {
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "OpenSSH", "ssh-keygen.exe"), arguments))!;
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("ssh-keygen did not finish.");
        }
    }

    private Task<SecurityKeySecret> DeriveAsync() => YubiKey.DeriveSecretAsync([credential], salt, CancellationToken.None);
}
