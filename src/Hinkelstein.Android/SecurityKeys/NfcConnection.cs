using Android.Nfc.Tech;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

namespace Hinkelstein.Android.SecurityKeys;

internal sealed class NfcConnection : IKeyConnection
{
    // The key computes for a moment before it answers, longer than cards usually may.
    private const int PatienceInMilliseconds = 10_000;

    private readonly IsoDep card;
    private readonly SmartCardTransport transport;

    public NfcConnection(IsoDep card)
    {
        this.card = card;
        this.transport = new SmartCardTransport(command => Guard(() => card.Transceive(command.ToArray())!));
    }

    public ICtapTransport Transport => this.transport;

    public static async Task<bool> TryConnectAsync(IsoDep card)
    {
        try
        {
            await ConnectAsync(card);
            return true;
        }
        catch (SecurityKeyException)
        {
            return false;
        }
    }

    public async Task OpenAsync(CancellationToken cancellation)
    {
        await ConnectAsync(this.card);
        await this.transport.SelectAsync();
    }

    public void Dispose()
    {
        try
        {
            this.card.Close();
        }
        catch (Exception exception) when (exception is Java.IO.IOException or Java.Lang.SecurityException)
        {
            // The key has already been taken away.
        }
    }

    private static Task ConnectAsync(IsoDep card) => Guard(() =>
    {
        if (!card.IsConnected)
        {
            card.Connect();
        }

        card.Timeout = PatienceInMilliseconds;
        return true;
    });

    private static Task<T> Guard<T>(Func<T> talk) => Task.Run(() =>
    {
        try
        {
            return talk();
        }
        catch (Exception exception) when (exception is Java.IO.IOException or Java.Lang.SecurityException or Java.Lang.IllegalStateException)
        {
            throw new SecurityKeyException(SecurityKeyProblem.TakenAway);
        }
    });
}
