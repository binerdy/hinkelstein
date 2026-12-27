using Hinkelstein.Core.Updates;

namespace Hinkelstein.Release;

// Run through create-signing-key.ps1 and sign-release.ps1.
internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        switch (args)
        {
            case ["create-key", var keyFolder, var signersFile]:
                await SigningKey.CreateAsync(keyFolder, signersFile);
                return 0;
            case ["sign", var tag, var releaseFolder, var keyFolder, var signersFile]:
                return await SignAsync(tag, releaseFolder, SigningKey.Load(keyFolder), signersFile);
            default:
                await Console.Error.WriteLineAsync("Use create-signing-key.ps1 or sign-release.ps1.");
                return 2;
        }
    }

    private static async Task<int> SignAsync(string tag, string folder, SigningKey key, string signersFile)
    {
        if (ReleaseVersion.Parse(tag) is null)
        {
            await Console.Error.WriteLineAsync($"'{tag}' is not a version such as 2026-12-27.17.");
            return 2;
        }

        var manifest = (await ReleaseManifest.DescribeAsync(tag, folder, CancellationToken.None)).Print();
        var path = Path.Combine(folder, ReleaseManifest.FileName);
        await File.WriteAllBytesAsync(path, manifest);

        var sshSignature = await key.SignWithSshAsync(path);
        var hybridSignature = await key.SignHybridAsync(manifest);
        await File.WriteAllBytesAsync($"{path}.pqsig", hybridSignature);

        // What the installed apps would refuse must never be published.
        var isAccepted = ReleaseSigner.ReadAll(await File.ReadAllTextAsync(signersFile)).Any(signer => signer.HasSigned(manifest, sshSignature, hybridSignature));
        await Console.Out.WriteLineAsync(isAccepted ? $"{tag} is signed." : "The apps would refuse this signature. Is this the right YubiKey?");
        return isAccepted ? 0 : 1;
    }
}
