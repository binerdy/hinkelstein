using System.Formats.Cbor;

namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

internal sealed record CtapInfo(bool CanDeriveSecrets, bool HasPin, bool HasPermissions, int PinProtocol)
{
    private const int Extensions = 2;
    private const int Options = 4;
    private const int PinProtocols = 6;

    public static CtapInfo Read(CborReader reader)
    {
        var extensions = new List<string>();
        var options = new Dictionary<string, bool>();
        var protocols = new List<int>();
        reader.ReadStartMap();
        while (reader.PeekState() != CborReaderState.EndMap)
        {
            switch (reader.ReadInt32())
            {
                case Extensions:
                    ReadList(reader, extensions, reader.ReadTextString);
                    break;
                case PinProtocols:
                    ReadList(reader, protocols, reader.ReadInt32);
                    break;
                case Options:
                    reader.ReadStartMap();
                    while (reader.PeekState() != CborReaderState.EndMap)
                    {
                        options[reader.ReadTextString()] = reader.ReadBoolean();
                    }

                    reader.ReadEndMap();
                    break;
                default:
                    reader.SkipValue();
                    break;
            }
        }

        return new CtapInfo(
            extensions.Contains("hmac-secret"),
            options.GetValueOrDefault("clientPin"),
            options.GetValueOrDefault("pinUvAuthToken"),
            protocols.Contains(2) ? 2 : 1);
    }

    private static void ReadList<T>(CborReader reader, List<T> target, Func<T> readItem)
    {
        reader.ReadStartArray();
        while (reader.PeekState() != CborReaderState.EndArray)
        {
            target.Add(readItem());
        }

        reader.ReadEndArray();
    }
}
