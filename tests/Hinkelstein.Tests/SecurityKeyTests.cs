using System.Buffers.Binary;
using System.Security.Cryptography;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;
using Hinkelstein.Tests.Support;

namespace Hinkelstein.Tests;

public sealed class SecurityKeyTests
{
    private static readonly byte[] Salt = SHA256.HashData("salt"u8);

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task The_same_credential_and_salt_give_the_same_secret(int pinProtocol)
    {
        var key = KeyWithPin(new SoftwareSecurityKey(pinProtocol, "1234"), "1234");
        var credential = await key.CreateCredentialAsync("Blue key", [], default);

        using var first = await key.DeriveSecretAsync([RandomNumberGenerator.GetBytes(48), credential], Salt, default);
        using var second = await key.DeriveSecretAsync([credential], Salt, default);
        using var other = await key.DeriveSecretAsync([credential], SHA256.HashData("other"u8), default);

        Assert.Equal(credential.ToArray(), first.Credential.ToArray());
        Assert.Equal(first.Secret.Span.ToArray(), second.Secret.Span.ToArray());
        Assert.NotEqual(first.Secret.Span.ToArray(), other.Secret.Span.ToArray());
    }

    [Fact]
    public async Task A_wrong_PIN_is_asked_again_with_the_attempts_left()
    {
        var prompt = new ScriptedPrompt("0000", "1234");
        var key = new CtapSecurityKey(new SoftwareSecurityKey(2, "1234"), prompt);

        await key.CreateCredentialAsync("Blue key", [], default);

        Assert.Equal([null, 7], prompt.AttemptsShown);
    }

    [Fact]
    public async Task Giving_up_and_unknown_keys_are_reported_as_such()
    {
        var device = new SoftwareSecurityKey(1, "1234");
        var key = KeyWithPin(device, "1234");
        var credential = await key.CreateCredentialAsync("Blue key", [], default);

        Assert.Equal(SecurityKeyProblem.AlreadyEnrolled, await ProblemOf(key.CreateCredentialAsync("Again", [credential], default)));
        Assert.Equal(SecurityKeyProblem.NotEnrolled, await ProblemOf(key.DeriveSecretAsync([new byte[48]], Salt, default)));
        Assert.Equal(
            SecurityKeyProblem.Cancelled,
            await ProblemOf(new CtapSecurityKey(device, new ScriptedPrompt()).DeriveSecretAsync([credential], Salt, default)));
    }

    [Fact]
    public async Task Long_messages_survive_being_cut_into_USB_reports()
    {
        var message = RandomNumberGenerator.GetBytes(500);
        var usb = new EchoingUsbDevice();
        var transport = new HidTransport(usb.WriteAsync, _ => usb.ReadAsync());
        await transport.OpenAsync(default);

        Assert.Equal(message, await transport.ExchangeAsync(message, default));
    }

    [Fact]
    public async Task Long_messages_survive_being_chained_over_NFC()
    {
        var message = RandomNumberGenerator.GetBytes(500);
        var received = new List<byte>();
        var pending = new Queue<byte>();
        byte[]? header = null;
        var transport = new SmartCardTransport(command =>
        {
            var bytes = command.ToArray();
            if (bytes[1] == 0x10)
            {
                header ??= bytes[1..4];
                if (!header.AsSpan().SequenceEqual(bytes.AsSpan(1, 3)))
                {
                    return Task.FromResult<byte[]>([0x6A, 0x86]);
                }

                received.AddRange(bytes.AsSpan(5, bytes[4]));
                if (bytes[0] == 0x90)
                {
                    return Task.FromResult<byte[]>([0x90, 0x00]);
                }

                foreach (var value in received)
                {
                    pending.Enqueue(value);
                }
            }

            var part = Enumerable.Range(0, Math.Min(200, pending.Count)).Select(_ => pending.Dequeue()).ToArray();
            return Task.FromResult<byte[]>(pending.Count > 0 ? [.. part, 0x61, (byte)Math.Min(pending.Count, 255)] : [.. part, 0x90, 0x00]);
        });

        Assert.Equal(message, await transport.ExchangeAsync(message, default));
    }

    [Fact]
    public async Task A_refusal_over_NFC_tells_the_reason()
    {
        var transport = new SmartCardTransport(_ => Task.FromResult<byte[]>([0x6A, 0x86]));
        var key = new CtapSecurityKey(new FixedConnector(transport), new ScriptedPrompt("1234"));

        var refusal = await Assert.ThrowsAsync<SecurityKeyException>(() => key.DeriveSecretAsync([new byte[48]], Salt, default));

        Assert.Equal(SecurityKeyProblem.Failed, refusal.Problem);
        Assert.Contains("0x6A86", refusal.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("0527", "5.2.7")]
    [InlineData("5.43", "5.4.3")]
    [InlineData("0100", null)]
    [InlineData("", null)]
    public void The_USB_release_number_tells_the_firmware(string release, string? firmware) => Assert.Equal(firmware, YubiKeyFirmware.FromUsb(release));

    [Fact]
    public void FIDO2_and_NFC_tell_the_firmware_too()
    {
        Assert.Equal("5.4.3", YubiKeyFirmware.FromFido(0x050403));
        Assert.Null(YubiKeyFirmware.FromFido(20260101));
        Assert.Equal("5.2.7", YubiKeyFirmware.FromGreeting("Virtual mgr - FW version 5.2.7"u8));
        Assert.Null(YubiKeyFirmware.FromGreeting(default));
    }

    private static CtapSecurityKey KeyWithPin(SoftwareSecurityKey device, string pin) =>
        new(device, new ScriptedPrompt([.. Enumerable.Repeat(pin, 20)]));

    private static async Task<SecurityKeyProblem> ProblemOf(Task work) => (await Assert.ThrowsAsync<SecurityKeyException>(() => work)).Problem;

    private sealed class ScriptedPrompt(params string[] pins) : IPinPrompt
    {
        private readonly Queue<string> remaining = new(pins);

        public List<int?> AttemptsShown { get; } = [];

        public Task<string?> AskAsync(int? attemptsLeft, CancellationToken cancellation)
        {
            this.AttemptsShown.Add(attemptsLeft);
            return Task.FromResult(this.remaining.TryDequeue(out var pin) ? pin : null);
        }
    }

    private sealed class FixedConnector(ICtapTransport transport) : ICtapConnector
    {
        public Task<T> WithKeyAsync<T>(Func<ICtapTransport, Task<T>> work, CancellationToken cancellation) => work(transport);
    }

    private sealed class EchoingUsbDevice
    {
        private readonly Queue<byte[]> reports = [];

        public Task WriteAsync(ReadOnlyMemory<byte> report)
        {
            var bytes = report.ToArray();
            this.reports.Enqueue(bytes);
            if (bytes[4] == 0x86)
            {
                bytes[6] = 17;
                BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(15), 0x01020304);
            }

            return Task.CompletedTask;
        }

        public Task<byte[]> ReadAsync() => Task.FromResult(this.reports.Dequeue());
    }
}
