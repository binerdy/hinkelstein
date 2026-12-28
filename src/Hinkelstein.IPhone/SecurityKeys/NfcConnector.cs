using CoreNFC;
using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

namespace Hinkelstein.IPhone.SecurityKeys;

// iOS shows its own sheet that asks to hold the YubiKey to the top of the iPhone.
internal sealed class NfcConnector : ICtapConnector
{
    public async Task<T> WithKeyAsync<T>(Func<ICtapTransport, Task<T>> work, CancellationToken cancellation)
    {
        if (!NFCReaderSession.ReadingAvailable)
        {
            throw new SecurityKeyException(SecurityKeyProblem.NotSupported);
        }

        using var search = new NfcSearch(Texts.Get("nfc.hold"));
        await using var stop = cancellation.Register(search.Cancel);
        var key = await search.FindAsync();
        try
        {
            var result = await TalkAsync(key, work);
            search.Finish();
            return result;
        }
        catch
        {
            search.Cancel();
            throw;
        }
    }

    private static async Task<T> TalkAsync<T>(INFCIso7816Tag key, Func<ICtapTransport, Task<T>> work)
    {
        var transport = new SmartCardTransport(command => NfcSearch.TransmitAsync(key, command));
        await transport.SelectAsync();
        return await work(transport);
    }
}
