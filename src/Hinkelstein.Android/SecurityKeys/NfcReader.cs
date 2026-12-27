using Android.Nfc;
using Android.Nfc.Tech;

namespace Hinkelstein.Android.SecurityKeys;

internal static class NfcReader
{
    public static async Task<IKeyConnection> WaitAsync(Activity activity, CancellationToken cancellation)
    {
        var found = new TaskCompletionSource<IsoDep>(TaskCreationOptions.RunContinuationsAsynchronously);
        var adapter = NfcAdapter.GetDefaultAdapter(activity);
        adapter?.EnableReaderMode(activity, new CardReceiver(card => found.TrySetResult(card)), NfcReaderFlags.NfcA | NfcReaderFlags.NfcB | NfcReaderFlags.SkipNdefCheck, null);
        void StopReading()
        {
            if (!activity.IsDestroyed)
            {
                adapter?.DisableReaderMode(activity);
            }
        }

        try
        {
            return new NfcConnection(await found.Task.WaitAsync(cancellation), StopReading);
        }
        catch (OperationCanceledException)
        {
            StopReading();
            throw;
        }
    }

    private sealed class CardReceiver(Action<IsoDep> found) : Java.Lang.Object, NfcAdapter.IReaderCallback
    {
        public void OnTagDiscovered(Tag? tag)
        {
            if (IsoDep.Get(tag) is { } card)
            {
                found(card);
            }
        }
    }
}
