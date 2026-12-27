using System.Security.Cryptography;

namespace Hinkelstein.Core.Foundation.Cryptography;

public sealed class SecretBytes : IDisposable
{
    // Pinned, because the garbage collector would otherwise leave unerased copies behind when it moves the array.
    private readonly byte[] bytes;

    private SecretBytes(int length) => this.bytes = GC.AllocateUninitializedArray<byte>(length, pinned: true);

    public int Length => this.bytes.Length;

    public ReadOnlySpan<byte> Span => this.bytes;

    public static SecretBytes Random(int length)
    {
        var secret = new SecretBytes(length);
        RandomNumberGenerator.Fill(secret.bytes);
        return secret;
    }

    public static SecretBytes CopyOf(ReadOnlySpan<byte> source)
    {
        var secret = new SecretBytes(source.Length);
        source.CopyTo(secret.bytes);
        return secret;
    }

    public static SecretBytes TakeOver(Span<byte> source)
    {
        var secret = CopyOf(source);
        CryptographicOperations.ZeroMemory(source);
        return secret;
    }

    public SecretBytes Copy() => CopyOf(this.bytes);

    public void Dispose() => CryptographicOperations.ZeroMemory(this.bytes);
}
