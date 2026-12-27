using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

namespace Hinkelstein.Android.SecurityKeys;

// Takes whichever comes first: a YubiKey held to the phone or one plugged into it.
internal sealed class PhoneConnector(Foreground foreground) : ICtapConnector
{
    public async Task<T> WithKeyAsync<T>(Func<ICtapTransport, Task<T>> work, CancellationToken cancellation)
    {
        if (foreground.Activity is not { } activity)
        {
            throw new SecurityKeyException(SecurityKeyProblem.Cancelled);
        }

        using var connection = await FindAsync(activity, cancellation);
        await connection.OpenAsync(cancellation);
        return await work(connection.Transport);
    }

    private static async Task<IKeyConnection> FindAsync(Activity activity, CancellationToken cancellation)
    {
        using var search = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        Task<IKeyConnection>[] ways = [NfcReader.WaitAsync(activity, search.Token), UsbReader.WaitAsync(activity, search.Token)];
        var first = await Task.WhenAny(ways);
        await search.CancelAsync();
        foreach (var unused in ways.Where(way => way != first))
        {
            await ReleaseAsync(unused);
        }

        return await first;
    }

    private static async Task ReleaseAsync(Task<IKeyConnection> unused)
    {
        await ((Task)unused).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (unused.IsCompletedSuccessfully)
        {
            (await unused).Dispose();
        }
    }
}
