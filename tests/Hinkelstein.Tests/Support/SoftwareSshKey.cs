using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.Ssh;

namespace Hinkelstein.Tests.Support;

// Signs the way "ssh-keygen -Y sign" does with a key of type ecdsa-sk.
internal sealed class SoftwareSshKey : IDisposable
{
    private const string Name = "sk-ecdsa-sha2-nistp256@openssh.com";
    private const string Application = "ssh:";

    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public byte[] PrintPublicKey()
    {
        var point = this.key.ExportParameters(includePrivateParameters: false).Q;
        return new SshWriter().Text(Name).Text("nistp256").Bytes([4, .. point.X!, .. point.Y!]).Text(Application).ToArray();
    }

    public string Sign(byte[] message, string purpose, byte flags = 1)
    {
        byte[] signed = [.. "SSHSIG"u8, .. new SshWriter().Text(purpose).Text(string.Empty).Text("sha512").Bytes(SHA512.HashData(message)).ToArray()];
        byte[] answered = [.. SHA256.HashData("ssh:"u8), flags, 0, 0, 0, 7, .. SHA256.HashData(signed)];
        var numbers = this.key.SignData(answered, HashAlgorithmName.SHA256);
        var proof = new SshWriter().Text(Name).Bytes(new SshWriter().Whole(numbers.AsSpan(0, 32)).Whole(numbers.AsSpan(32)).ToArray()).Byte(flags).Number(7);
        byte[] file = [.. "SSHSIG"u8, .. new SshWriter().Number(1).Bytes(this.PrintPublicKey()).Text(purpose).Text(string.Empty).Text("sha512").Bytes(proof.ToArray()).ToArray()];
        return $"-----BEGIN SSH SIGNATURE-----\n{Convert.ToBase64String(file, Base64FormattingOptions.InsertLineBreaks)}\n-----END SSH SIGNATURE-----\n";
    }

    public void Dispose() => this.key.Dispose();
}
