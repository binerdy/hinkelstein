using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Syncing;
using Hinkelstein.Core.Syncing.Internet;

namespace Hinkelstein.App.Devices;

// Fetches the databases over the way that led to the other device, because the two may never meet in one network.
internal static class FirstSync
{
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(10);

    public static async Task RunAsync(SyncHub? hub, string code)
    {
        if (hub is null)
        {
            return;
        }

        using var ending = new CancellationTokenSource(Patience);
        try
        {
            await new SyncVisit(hub, LinkScan.WayTo(code)).StayAsync(isReached => EndIf(isReached, ending), ending.Token);
        }
        catch (OperationCanceledException)
        {
            // It is done, or the other device has closed the way.
        }
    }

    private static void EndIf(bool isReached, CancellationTokenSource ending)
    {
        if (isReached)
        {
            ending.Cancel();
        }
    }
}
