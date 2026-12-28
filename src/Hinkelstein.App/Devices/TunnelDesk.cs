using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Syncing.Internet;

namespace Hinkelstein.App.Devices;

// Gets Cloudflare's program onto this computer, but only after the user agreed.
internal sealed class TunnelDesk(Workspace workspace)
{
    public static HttpClient Http { get; } = new();

    public static bool IsPossibleHere => TunnelRelease.ForThisComputer is not null;

    // Null if this computer has to do without a tunnel.
    public async Task<TunnelProgram?> PrepareAsync(CancellationToken cancellation)
    {
        if (TunnelRelease.ForThisComputer is not { } release)
        {
            return null;
        }

        var program = new TunnelProgram(Path.Combine(workspace.Platform.DataFolder, "tools"), release);
        return await program.IsReadyAsync(cancellation) || await this.FetchAsync(program, release, cancellation) ? program : null;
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
