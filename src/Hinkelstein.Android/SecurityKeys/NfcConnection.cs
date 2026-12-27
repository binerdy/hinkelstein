using Android.Nfc.Tech;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

namespace Hinkelstein.Android.SecurityKeys;

internal sealed class NfcConnection : IKeyConnection
{
    // The key computes for a moment before it answers, longer than cards usually may.
    private const int PatienceInMilliseconds = 10_000;

    private readonly IsoDep card;
    private readonly Action stopReading;
    private readonly SmartCardTransport transport;

    public NfcConnection(IsoDep card, Action stopReading)
    {
        this.card = card;
        this.stopReading = stopReading;
        this.transport = new SmartCardTransport(command => Guard(() => card.Transceive(command.ToArray())!));
    }

    public ICtapTransport Transport => this.transport;

    public async Task OpenAsync(CancellationToken cancellation)
    {
        await Guard<byte[]>(() =>
        {
            this.card.Connect();
            this.card.Timeout = PatienceInMilliseconds;
            return [];
        });
        await this.transport.SelectAsync();
    }

    public void Dispose()
    {
        try
        {
            this.card.Close();
        }
        catch (Java.IO.IOException)
        {
            // The key has already been taken away.
        }

        this.stopReading();
    }

    private static Task<T> Guard<T>(Func<T> talk) => Task.Run(() =>
    {
        try
        {
            return talk();
        }
        catch (Exception exception) when (exception is Java.IO.IOException or Java.Lang.SecurityException or Java.Lang.IllegalStateException)
        {
            throw new CtapException("The security key was taken away too early.", exception);
        }
    });
}
