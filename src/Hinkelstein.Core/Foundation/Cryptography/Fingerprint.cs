using System.Security.Cryptography;

namespace Hinkelstein.Core.Foundation.Cryptography;

internal static class Fingerprint
{
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int GroupSize = 4;
    private const int ShortGroups = 2;

    public static string Of(ReadOnlySpan<byte> publicKey) => Encode(SHA256.HashData(publicKey));

    public static string Shorten(string fingerprint) => Group(fingerprint[..(GroupSize * ShortGroups)]);

    public static string Group(string text) => string.Join('-', text.Chunk(GroupSize).Select(group => new string(group)));

    public static string Encode(ReadOnlySpan<byte> bytes)
    {
        var text = new char[((bytes.Length * 8) + 4) / 5];
        for (var index = 0; index < text.Length; index++)
        {
            text[index] = Alphabet[ReadFiveBits(bytes, index * 5)];
        }

        return new string(text);
    }

    public static byte[]? Decode(string text, int length)
    {
        var normalized = text.ToUpperInvariant().Replace('O', '0').Replace('I', '1').Replace('L', '1')
            .Where(char.IsLetterOrDigit).ToArray();
        if (normalized.Length != ((length * 8) + 4) / 5)
        {
            return null;
        }

        var bytes = new byte[length];
        for (var index = 0; index < normalized.Length; index++)
        {
            var value = Alphabet.IndexOf(normalized[index], StringComparison.Ordinal);
            if (value < 0)
            {
                return null;
            }

            WriteFiveBits(bytes, index * 5, value);
        }

        return bytes;
    }

    private static int ReadFiveBits(ReadOnlySpan<byte> bytes, int position)
    {
        var value = 0;
        for (var bit = position; bit < position + 5; bit++)
        {
            var isSet = bit / 8 < bytes.Length && (bytes[bit / 8] & (0x80 >> (bit % 8))) != 0;
            value = (value << 1) | (isSet ? 1 : 0);
        }

        return value;
    }

    private static void WriteFiveBits(byte[] bytes, int position, int value)
    {
        for (var offset = 0; offset < 5; offset++)
        {
            var bit = position + offset;
            if (bit / 8 < bytes.Length && (value & (0x10 >> offset)) != 0)
            {
                bytes[bit / 8] |= (byte)(0x80 >> (bit % 8));
            }
        }
    }
}
