namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

// CTAP2 inside smart card commands, as used over NFC.
public sealed class SmartCardTransport(Func<ReadOnlyMemory<byte>, Task<byte[]>> transmit) : ICtapTransport
{
    private const int ChunkSize = 240;
    private const byte MoreData = 0x61;
    private const int Success = 0x9000;
    private const int StillWorking = 0x9100;

    // Every part of a cut message needs the same header, or the key refuses the last one.
    private static readonly byte[] Message = [0x10, 0x80, 0x00];
    private static readonly byte[] SelectManagement = [0x00, 0xA4, 0x04, 0x00, 0x08, 0xA0, 0x00, 0x00, 0x05, 0x27, 0x47, 0x11, 0x17, 0x00];
    private static readonly byte[] SelectFido = [0x00, 0xA4, 0x04, 0x00, 0x08, 0xA0, 0x00, 0x00, 0x06, 0x47, 0x2F, 0x00, 0x01, 0x00];
    private static readonly byte[] AskAgain = [0x80, 0x11, 0x00, 0x00, 0x00];

    public string? Firmware { get; private set; }

    public async Task SelectAsync()
    {
        var (known, greeting) = await this.SendAsync(SelectManagement).ConfigureAwait(false);
        this.Firmware = known == Success ? YubiKeyFirmware.FromGreeting(greeting) : null;
        var (status, _) = await this.SendAsync(SelectFido).ConfigureAwait(false);
        if (status != Success)
        {
            throw new SecurityKeyException(SecurityKeyProblem.NotSupported);
        }
    }

    public async Task<byte[]> ExchangeAsync(ReadOnlyMemory<byte> command, CancellationToken cancellation)
    {
        var rest = command;
        while (rest.Length > ChunkSize)
        {
            var (taken, _) = await this.SendAsync([0x90, .. Message, ChunkSize, .. rest.Span[..ChunkSize]]).ConfigureAwait(false);
            RequireSuccess(taken);
            rest = rest[ChunkSize..];
        }

        var (status, data) = await this.SendAsync([0x80, .. Message, (byte)rest.Length, .. rest.Span, 0x00]).ConfigureAwait(false);
        while (status == StillWorking)
        {
            await Task.Delay(100, cancellation).ConfigureAwait(false);
            (status, data) = await this.SendAsync(AskAgain).ConfigureAwait(false);
        }

        RequireSuccess(status);
        return data;
    }

    private static void RequireSuccess(int status)
    {
        if (status != Success)
        {
            throw new CtapException($"The security key answered with card status 0x{status:X4}.");
        }
    }

    private async Task<(int Status, byte[] Data)> SendAsync(byte[] command)
    {
        List<byte> data = [];
        var answer = await transmit(command).ConfigureAwait(false);
        while (answer.Length >= 2 && answer[^2] == MoreData)
        {
            data.AddRange(answer[..^2]);
            answer = await transmit((byte[])[0x00, 0xC0, 0x00, 0x00, answer[^1]]).ConfigureAwait(false);
        }

        if (answer.Length < 2)
        {
            throw new SecurityKeyException(SecurityKeyProblem.TakenAway);
        }

        data.AddRange(answer[..^2]);
        return ((answer[^2] << 8) | answer[^1], [.. data]);
    }
}
