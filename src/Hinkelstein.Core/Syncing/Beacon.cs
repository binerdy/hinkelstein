using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Syncing;

// "I am here", readable only by linked devices. To everyone else it is noise that looks different every time.
internal static class Beacon
{
    private const int NonceSize = 16;
    private const int TagSize = 16;
    private const int TagsPerStep = 8;
    private const int HeaderSize = 4 + sizeof(ushort) + NonceSize;

    private static ReadOnlySpan<byte> Magic => "HNKB"u8;

    public static byte[] Create(string me, ushort port, IReadOnlyList<Link> links)
    {
        // Padded with random tags, so the size does not reveal the exact number of linked devices.
        var tagCount = ((links.Count / TagsPerStep) + 1) * TagsPerStep;
        var beacon = RandomNumberGenerator.GetBytes(HeaderSize + (tagCount * TagSize));
        Magic.CopyTo(beacon);
        BinaryPrimitives.WriteUInt16BigEndian(beacon.AsSpan(Magic.Length), port);
        for (var index = 0; index < links.Count; index++)
        {
            TagFor(links[index], me, beacon.AsSpan(0, HeaderSize)).CopyTo(beacon.AsSpan(HeaderSize + (index * TagSize)));
        }

        return beacon;
    }

    public static (Link Link, ushort Port)? Recognise(ReadOnlySpan<byte> beacon, IReadOnlyList<Link> links)
    {
        if (beacon.Length < HeaderSize || !beacon.StartsWith(Magic))
        {
            return null;
        }

        foreach (var link in links)
        {
            var expected = TagFor(link, link.Device, beacon[..HeaderSize]);
            for (var start = HeaderSize; start + TagSize <= beacon.Length; start += TagSize)
            {
                if (CryptographicOperations.FixedTimeEquals(expected, beacon.Slice(start, TagSize)))
                {
                    return (link, BinaryPrimitives.ReadUInt16BigEndian(beacon[Magic.Length..]));
                }
            }
        }

        return null;
    }

    private static ReadOnlySpan<byte> TagFor(Link link, string sender, ReadOnlySpan<byte> header) =>
        HMACSHA256.HashData(link.BeaconKey.Span, (byte[])[.. header, .. Encoding.UTF8.GetBytes(sender)]).AsSpan(0, TagSize);
}
