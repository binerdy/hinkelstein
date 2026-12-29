using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Updates;

namespace Hinkelstein.App.Updating;

// Looks for a new version once a day, but downloads and installs it only when the user says so.
public sealed partial class UpdateDesk(Workspace workspace) : ObservableObject
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    private bool isLooking;

    public bool HasNews => ReleaseVersion.Parse(workspace.Settings.Current.NewestVersion ?? string.Empty) is { } newest
        && !(ReleaseVersion.Parse(AppVersion.Installed) >= newest);

    public string Offer => Texts.Format("update.offer", workspace.Settings.Current.NewestVersion ?? string.Empty);

    private bool IsDue
    {
        get
        {
            var passed = workspace.Place.Time.GetUtcNow() - workspace.Settings.Current.LookedForUpdatesAt;
            return passed is null || passed >= Interval || passed < TimeSpan.Zero;
        }
    }

    public async Task LookIfDueAsync()
    {
        if (this.isLooking || !this.IsDue || !workspace.Settings.Current.LooksForUpdates || !workspace.Platform.Updater.CanUpdate)
        {
            return;
        }

        this.isLooking = true;
        try
        {
            this.Note(await workspace.Platform.Updater.FindAsync(CancellationToken.None));
        }
        catch (UpdateException)
        {
            this.Note(null);
            workspace.Activity.Warn(Texts.Get("problem.update"));
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or OperationCanceledException)
        {
            // Offline; the next attempt follows in a few minutes.
        }
        finally
        {
            this.isLooking = false;
        }
    }

    [RelayCommand]
    public Task InstallAsync() => workspace.Activity.RunAsync("busy.update", async cancellation =>
    {
        var version = await workspace.Platform.Updater.PrepareAsync(cancellation);
        this.Note(version);
        if (version is null)
        {
            workspace.Activity.Tell(Texts.Get("update.none"));
            return;
        }

        if (await workspace.Dialogs.AskAsync(new Question { Title = Texts.Format("update.ready", version), Accept = Texts.Get("update.install") }, cancellation))
        {
            workspace.Platform.Updater.InstallAndRestart();
        }
    });

    private void Note(string? version)
    {
        workspace.Settings.Change(settings => settings with { NewestVersion = version, LookedForUpdatesAt = workspace.Place.Time.GetUtcNow() });
        this.OnPropertyChanged(nameof(this.HasNews));
        this.OnPropertyChanged(nameof(this.Offer));
    }
}
