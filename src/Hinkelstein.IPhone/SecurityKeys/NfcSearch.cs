using CoreNFC;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

namespace Hinkelstein.IPhone.SecurityKeys;

internal sealed class NfcSearch : NFCTagReaderSessionDelegate
{
    private readonly TaskCompletionSource<INFCIso7816Tag> found = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly NFCTagReaderSession session;

    public NfcSearch(string invitation)
    {
        this.session = new NFCTagReaderSession(NFCPollingOption.Iso14443, this, null) { AlertMessage = invitation };
        this.session.BeginSession();
    }

    public static Task<byte[]> TransmitAsync(INFCIso7816Tag key, ReadOnlyMemory<byte> command)
    {
        var answered = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        key.SendCommand(new NFCIso7816Apdu(NSData.FromArray(command.ToArray())), (data, first, second, error) =>
        {
            if (error is null)
            {
                answered.TrySetResult([.. data.ToArray(), first, second]);
            }
            else
            {
                answered.TrySetException(new CtapException("The security key was taken away too early."));
            }
        });
        return answered.Task;
    }

    public Task<INFCIso7816Tag> FindAsync() => this.found.Task;

    public void Finish() => this.session.InvalidateSession();

    public void Cancel() => this.session.InvalidateSession();

    public override void DidDetectTags(NFCTagReaderSession session, INFCTag[] tags)
    {
        var tag = tags.FirstOrDefault(tag => tag.Type == NFCTagType.Iso7816Compatible);
        if (tag?.AsNFCIso7816Tag is not { } key)
        {
            session.RestartPolling();
            return;
        }

        session.ConnectTo(tag, error =>
        {
            if (error is null)
            {
                this.found.TrySetResult(key);
            }
            else
            {
                session.RestartPolling();
            }
        });
    }

    // The user closed the sheet, or iOS closed it after a minute.
    public override void DidInvalidate(NFCTagReaderSession session, NSError error) =>
        this.found.TrySetException(new SecurityKeyException(SecurityKeyProblem.Cancelled));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.session.Dispose();
        }

        base.Dispose(disposing);
    }
}
