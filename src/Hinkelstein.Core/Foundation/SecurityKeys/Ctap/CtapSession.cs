using System.Formats.Cbor;
using System.Security.Cryptography;
using System.Text;
using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

// One conversation with one security key, from https://fidoalliance.org/specs/fido-v2.1-ps-20210615/.
internal sealed class CtapSession(ICtapTransport transport, CancellationToken cancellation)
{
    private const byte MakeCredential = 0x01;
    private const byte GetAssertion = 0x02;
    private const byte GetInfo = 0x04;
    private const byte ClientPin = 0x06;

    private const int GetRetries = 0x01;
    private const int GetKeyAgreement = 0x02;
    private const int GetPinToken = 0x05;
    private const int GetPinTokenWithPermissions = 0x09;

    private const int PermissionToCreate = 0x01;
    private const int PermissionToAssert = 0x02;

    private const int AuthenticatorDataHeader = 37;
    private const int ExtensionDataFlag = 0x80;
    private const int UserVerifiedFlag = 0x04;
    private const int EdDsa = -8;
    private const int Es256 = -7;

    public async Task<CtapInfo> GetInfoAsync() => CtapInfo.Read(await this.CallAsync(GetInfo, null).ConfigureAwait(false));

    public async Task<int> GetPinAttemptsAsync(int protocol)
    {
        var reader = await this.CallAsync(ClientPin, writer => WriteMap(writer, (1, w => w.WriteInt32(protocol)), (2, w => w.WriteInt32(GetRetries))))
            .ConfigureAwait(false);
        return ReadField(reader, 3, reader.ReadInt32);
    }

    public async Task<PinProtocol> AgreeAsync(int protocol)
    {
        var reader = await this.CallAsync(ClientPin, writer => WriteMap(writer, (1, w => w.WriteInt32(protocol)), (2, w => w.WriteInt32(GetKeyAgreement))))
            .ConfigureAwait(false);
        return new PinProtocol(protocol, ReadField(reader, 1, () => CoseKey.Read(reader)));
    }

    public async Task<SecretBytes> UnlockAsync(PinProtocol protocol, CtapInfo info, string pin, bool toCreate)
    {
        var pinHash = SHA256.HashData(Encoding.UTF8.GetBytes(pin.Normalize(NormalizationForm.FormC))).AsSpan(0, 16).ToArray();
        List<(int Key, Action<CborWriter> Write)> fields =
        [
            (1, writer => writer.WriteInt32(protocol.Version)),
            (2, writer => writer.WriteInt32(info.HasPermissions ? GetPinTokenWithPermissions : GetPinToken)),
            (3, writer => CoseKey.Write(writer, protocol.PublicKey)),
            (6, writer => writer.WriteByteString(protocol.Encrypt(pinHash))),
        ];
        if (info.HasPermissions)
        {
            fields.Add((9, writer => writer.WriteInt32(toCreate ? PermissionToCreate : PermissionToAssert)));
            fields.Add((10, writer => writer.WriteTextString(RelyingParty.Id)));
        }

        var reader = await this.CallAsync(ClientPin, writer => WriteMap(writer, [.. fields])).ConfigureAwait(false);
        CryptographicOperations.ZeroMemory(pinHash);
        return SecretBytes.TakeOver(protocol.Decrypt(ReadField(reader, 2, () => reader.ReadByteString())));
    }

    public async Task<ReadOnlyMemory<byte>> CreateCredentialAsync(
        PinProtocol protocol, SecretBytes pinToken, string userName, IReadOnlyList<ReadOnlyMemory<byte>> excluded)
    {
        var challenge = RandomNumberGenerator.GetBytes(SHA256.HashSizeInBytes);
        var reader = await this.CallAsync(MakeCredential, writer => WriteMap(
            writer,
            (1, w => w.WriteByteString(challenge)),
            (2, w => WriteTextMap(w, ("id", x => x.WriteTextString(RelyingParty.Id)), ("name", x => x.WriteTextString(RelyingParty.Name)))),
            (3, w => WriteTextMap(w, ("id", x => x.WriteByteString(RandomNumberGenerator.GetBytes(16))), ("name", x => x.WriteTextString(userName)))),
            (4, w => WriteList(w, [EdDsa, Es256], WriteAlgorithm)),
            (5, w => WriteList(w, excluded, WriteCredential)),
            (6, w => WriteTextMap(w, ("hmac-secret", x => x.WriteBoolean(true)))),
            (7, w => WriteTextMap(w, ("rk", x => x.WriteBoolean(false)))),
            (8, w => w.WriteByteString(protocol.Authenticate(pinToken.Span, challenge))),
            (9, w => w.WriteInt32(protocol.Version)))).ConfigureAwait(false);
        var data = ReadField(reader, 2, () => reader.ReadByteString());

        const int GuidSize = 16;
        var lengthStart = AuthenticatorDataHeader + GuidSize;
        var length = (data[lengthStart] << 8) | data[lengthStart + 1];
        return data.AsMemory(lengthStart + 2, length);
    }

    public async Task<SecurityKeySecret> DeriveSecretAsync(
        PinProtocol protocol, SecretBytes pinToken, IReadOnlyList<ReadOnlyMemory<byte>> credentials, ReadOnlyMemory<byte> salt)
    {
        var challenge = RandomNumberGenerator.GetBytes(SHA256.HashSizeInBytes);
        var sealedSalt = protocol.Encrypt(salt.Span);
        var reader = await this.CallAsync(GetAssertion, writer => WriteMap(
            writer,
            (1, w => w.WriteTextString(RelyingParty.Id)),
            (2, w => w.WriteByteString(challenge)),
            (3, w => WriteList(w, credentials, WriteCredential)),
            (4, w => WriteTextMap(w, ("hmac-secret", x => WriteMap(
                x,
                (1, y => CoseKey.Write(y, protocol.PublicKey)),
                (2, y => y.WriteByteString(sealedSalt)),
                (3, y => y.WriteByteString(protocol.Authenticate(sealedSalt))),
                (4, y => y.WriteInt32(protocol.Version)))))),
            (6, w => w.WriteByteString(protocol.Authenticate(pinToken.Span, challenge))),
            (7, w => w.WriteInt32(protocol.Version)))).ConfigureAwait(false);

        // Keys may leave out the credential if only one was allowed.
        var credential = credentials[0];
        byte[] data = [];
        reader.ReadStartMap();
        while (reader.PeekState() != CborReaderState.EndMap)
        {
            switch (reader.ReadInt32())
            {
                case 1:
                    credential = ReadCredentialId(reader);
                    break;
                case 2:
                    data = reader.ReadByteString();
                    break;
                default:
                    reader.SkipValue();
                    break;
            }
        }

        return new SecurityKeySecret(credential, SecretBytes.TakeOver(protocol.Decrypt(ReadSealedSecret(data))));
    }

    private static byte[] ReadSealedSecret(byte[] data)
    {
        const int FlagsPosition = 32;
        var isUsable = data.Length > AuthenticatorDataHeader
            && (data[FlagsPosition] & ExtensionDataFlag) != 0
            && (data[FlagsPosition] & UserVerifiedFlag) != 0;
        if (!isUsable)
        {
            throw new SecurityKeyException(SecurityKeyProblem.NotSupported);
        }

        var extensions = new CborReader(data.AsMemory(AuthenticatorDataHeader), CborConformanceMode.Lax);
        extensions.ReadStartMap();
        while (extensions.PeekState() != CborReaderState.EndMap)
        {
            if (extensions.ReadTextString() == "hmac-secret")
            {
                return extensions.ReadByteString();
            }

            extensions.SkipValue();
        }

        throw new SecurityKeyException(SecurityKeyProblem.NotSupported);
    }

    private static byte[] ReadCredentialId(CborReader reader)
    {
        byte[] id = [];
        reader.ReadStartMap();
        while (reader.PeekState() != CborReaderState.EndMap)
        {
            if (reader.ReadTextString() == "id")
            {
                id = reader.ReadByteString();
            }
            else
            {
                reader.SkipValue();
            }
        }

        reader.ReadEndMap();
        return id;
    }

    private static T ReadField<T>(CborReader reader, int wanted, Func<T> read)
    {
        reader.ReadStartMap();
        while (reader.PeekState() != CborReaderState.EndMap)
        {
            if (reader.ReadInt32() == wanted)
            {
                return read();
            }

            reader.SkipValue();
        }

        throw new CtapException($"The answer of the security key lacks field {wanted}.");
    }

    private static void WriteAlgorithm(CborWriter writer, int algorithm) =>
        WriteTextMap(writer, ("alg", w => w.WriteInt32(algorithm)), ("type", w => w.WriteTextString("public-key")));

    private static void WriteCredential(CborWriter writer, ReadOnlyMemory<byte> id) =>
        WriteTextMap(writer, ("id", w => w.WriteByteString(id.Span)), ("type", w => w.WriteTextString("public-key")));

    private static void WriteList<T>(CborWriter writer, IReadOnlyList<T> items, Action<CborWriter, T> write)
    {
        writer.WriteStartArray(items.Count);
        foreach (var item in items)
        {
            write(writer, item);
        }

        writer.WriteEndArray();
    }

    private static void WriteMap(CborWriter writer, params IReadOnlyList<(int Key, Action<CborWriter> Write)> fields)
    {
        writer.WriteStartMap(fields.Count);
        foreach (var (key, write) in fields)
        {
            writer.WriteInt32(key);
            write(writer);
        }

        writer.WriteEndMap();
    }

    private static void WriteTextMap(CborWriter writer, params IReadOnlyList<(string Key, Action<CborWriter> Write)> fields)
    {
        writer.WriteStartMap(fields.Count);
        foreach (var (key, write) in fields)
        {
            writer.WriteTextString(key);
            write(writer);
        }

        writer.WriteEndMap();
    }

    private async Task<CborReader> CallAsync(byte command, Action<CborWriter>? write)
    {
        var writer = new CborWriter(CborConformanceMode.Ctap2Canonical);
        write?.Invoke(writer);
        byte[] request = [command, .. write is null ? [] : writer.Encode()];
        var answer = await transport.ExchangeAsync(request, cancellation).ConfigureAwait(false);
        if (answer.Length == 0)
        {
            throw new CtapException("The security key sent an empty answer.");
        }

        return answer[0] == CtapStatus.Ok
            ? new CborReader(answer.AsMemory(1), CborConformanceMode.Lax)
            : throw new CtapException(answer[0]);
    }
}
