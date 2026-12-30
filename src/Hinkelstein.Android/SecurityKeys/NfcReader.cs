using Android.Nfc;
using Android.Nfc.Tech;

namespace Hinkelstein.Android.SecurityKeys;

// Listens as long as one of our screens is open. Otherwise Android reads the YubiKey itself and offers to open its web link.
internal sealed class NfcReader
{
    private const NfcReaderFlags YubiKeys = NfcReaderFlags.NfcA | NfcReaderFlags.NfcB | NfcReaderFlags.SkipNdefCheck;

    // After the lock screen, Android can refuse the first request without a word. Repeating one that already holds changes nothing.
    private static readonly TimeSpan Repetition = TimeSpan.FromSeconds(1);

    private readonly Lock gate = new();
    private readonly Foreground foreground;
    private readonly CardReceiver receiver;
    private TaskCompletionSource<IsoDep>? waiting;
    private IsoDep? nearby;

    public NfcReader(Foreground foreground)
    {
        this.foreground = foreground;
        this.receiver = new CardReceiver(this.Receive);
        foreground.Resumed += (_, _) => this.Listen();
        foreground.Focused += (_, _) => this.Listen();
    }

    public async Task<IKeyConnection> WaitAsync(CancellationToken cancellation)
    {
        if (this.TakeNearby() is { } early && await NfcConnection.TryConnectAsync(early))
        {
            return new NfcConnection(early);
        }

        var found = new TaskCompletionSource<IsoDep>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (this.gate)
        {
            this.waiting = found;
        }

        try
        {
            return new NfcConnection(await this.ListenUntilAsync(found.Task, cancellation));
        }
        finally
        {
            lock (this.gate)
            {
                this.waiting = null;
            }
        }
    }

    private async Task<IsoDep> ListenUntilAsync(Task<IsoDep> found, CancellationToken cancellation)
    {
        do
        {
            cancellation.ThrowIfCancellationRequested();
            this.Listen();
        }
        while (await Task.WhenAny(found, Task.Delay(Repetition, cancellation)) != found);
        return await found;
    }

    private void Listen()
    {
        if (this.foreground.Activity is { IsDestroyed: false } activity)
        {
            NfcAdapter.GetDefaultAdapter(activity)?.EnableReaderMode(activity, this.receiver, YubiKeys, null);
        }
    }

    private void Receive(IsoDep card)
    {
        lock (this.gate)
        {
            this.nearby = this.waiting?.TrySetResult(card) == true ? null : card;
        }
    }

    // Android reports a key only when it arrives, so one held to the phone before we asked has to be remembered.
    private IsoDep? TakeNearby()
    {
        lock (this.gate)
        {
            var card = this.nearby;
            this.nearby = null;
            return card;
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
