using System.Text;
using Hinkelstein.Core.Foundation.Ssh;

namespace Hinkelstein.Core.Shell.Ssh;

// What a signature is for: signing in as a user, or signing a file, for example a Git commit.
public sealed record SshPurpose(string KeyTitle, bool IsLogin, string Name)
{
    private const byte UserAuthentication = 50;

    private static readonly byte[] FileSignature = Encoding.ASCII.GetBytes("SSHSIG");

    // Null for anything SSH would not ask for. Otherwise a program could have it sign tokens or documents.
    internal static SshPurpose? Read(ReadOnlyMemory<byte> data, ReadOnlyMemory<byte> key, string keyTitle)
    {
        try
        {
            return data.Span.StartsWith(FileSignature) ? ReadFile(data, keyTitle) : ReadLogin(data, key, keyTitle);
        }
        catch (Exception exception) when (exception is InvalidDataException or OverflowException)
        {
            return null;
        }
    }

    // OpenSSH, PROTOCOL.sshsig
    private static SshPurpose? ReadFile(ReadOnlyMemory<byte> data, string keyTitle)
    {
        var reader = new SshReader(data[FileSignature.Length..]);
        var purpose = reader.Text();
        reader.Bytes();
        var isHash = reader.Text() is "sha256" or "sha512" && reader.Bytes().Length is 32 or 64;
        return isHash && reader.IsAtEnd ? new SshPurpose(keyTitle, IsLogin: false, purpose) : null;
    }

    // RFC 4252, section 7, and the variant of OpenSSH that also names the server's key.
    private static SshPurpose? ReadLogin(ReadOnlyMemory<byte> data, ReadOnlyMemory<byte> key, string keyTitle)
    {
        var reader = new SshReader(data);
        var isSession = reader.Bytes().Length > 0;
        var isRequest = reader.Byte() == UserAuthentication;
        var user = reader.Text();
        var isConnection = reader.Text() == "ssh-connection";
        var method = reader.Text();
        var isSigned = reader.Byte() == 1;
        reader.Bytes();
        var isThisKey = reader.Bytes().Span.SequenceEqual(key.Span);
        if (method == "publickey-hostbound-v00@openssh.com")
        {
            reader.Bytes();
        }
        else if (method != "publickey")
        {
            return null;
        }

        return isSession && isRequest && isConnection && isSigned && isThisKey && reader.IsAtEnd
            ? new SshPurpose(keyTitle, IsLogin: true, user)
            : null;
    }
}
