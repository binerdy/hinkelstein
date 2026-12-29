using System.Security.Cryptography;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Foundation.Tunnels;

namespace Hinkelstein.App.Devices;

// Gets Cloudflare's program onto this computer, but only after the user agreed.
internal sealed class TunnelDesk(Workspace workspace)
{
    public static HttpClient Http { get; } = new();

    public static bool IsPossibleHere => TunnelRelease.ForThisComputer is not null;

    private TunnelProgram? Program =>
        TunnelRelease.ForThisComputer is { } release ? new TunnelProgram(Path.Combine(workspace.Platform.DataFolder, "tools"), release) : null;

    public static async Task<bool> TryAsync(Func<Task> open)
    {
        try
        {
            await open();
            return true;
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or TimeoutException or OperationCanceledException or UnauthorizedAccessException
            or CryptographicException or System.Text.Json.JsonException or System.ComponentModel.Win32Exception or ObjectDisposedException)
        {
            return false;
        }
    }

    // Null if the program is not here yet.
    public async Task<TunnelProgram?> FindAsync(CancellationToken cancellation)
    {
        TunnelProgram? found = null;
        await TryAsync(async () => found = this.Program is { } program && await program.IsReadyAsync(cancellation) ? program : null);
        return found;
    }

    // Null if this computer has to do without a tunnel.
    public async Task<TunnelProgram?> PrepareAsync(CancellationToken cancellation)
    {
        if (await this.FindAsync(cancellation) is { } found)
        {
            return found;
        }

        return this.Program is { } program && await this.FetchAsync(program, TunnelRelease.ForThisComputer!, cancellation) ? program : null;
    }

    private async Task<bool> FetchAsync(TunnelProgram program, TunnelRelease release, CancellationToken cancellation)
    {
        var question = new Question
        {
            Title = Texts.Get("tunnel.fetch"),
            Message = Texts.Format("tunnel.fetchHelp", release.Megabytes),
            Accept = Texts.Get("tunnel.fetchYes"),
            Refuse = Texts.Get("tunnel.fetchNo"),
        };
        return await workspace.Dialogs.AskAsync(question, cancellation)
            && await workspace.Activity.RunAsync("busy.tunnel", stop => program.FetchAsync(Http, stop));
    }
}
