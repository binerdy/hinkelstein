namespace Hinkelstein.Core.Syncing;

public sealed class SyncedEventArgs(string device, SyncResult result) : EventArgs
{
    public string Device => device;

    public SyncResult Result => result;
}
