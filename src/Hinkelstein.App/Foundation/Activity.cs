using System.Security.Cryptography;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Hinkelstein.Core.Backups;
using Hinkelstein.Core.Devices;
using Hinkelstein.Core.Foundation.Programs;
using Hinkelstein.Core.Foundation.SecurityKeys;
using Hinkelstein.Core.Importing;
using Hinkelstein.Core.Updates;
using Hinkelstein.Core.Vaults;

namespace Hinkelstein.App.Foundation;

// Runs work the user has to wait for and tells in plain words how it went.
public sealed partial class Activity(string touchText) : ObservableObject
{
    private static readonly TimeSpan NoticeTime = TimeSpan.FromSeconds(5);

    private CancellationTokenSource? current;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    public partial string Busy { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    public partial string Notice { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsProblem { get; private set; }

    public bool IsBusy => this.Busy.Length > 0;

    public bool HasNotice => this.Notice.Length > 0;

    public Task<bool> TouchAsync(Func<CancellationToken, Task> work) => this.RunAsync(touchText, work);

    public async Task<bool> RunAsync(string busyText, Func<CancellationToken, Task> work)
    {
        if (this.current is not null)
        {
            return false;
        }

        using var cancellation = new CancellationTokenSource();
        this.current = cancellation;
        this.Busy = Texts.Get(busyText);
        this.Notice = string.Empty;
        try
        {
            await work(cancellation.Token);
            return true;
        }
        catch (Exception exception) when (Explain(exception) is { } text)
        {
            if (text.Length > 0)
            {
                _ = this.TellAsync(text, isProblem: true);
            }

            return false;
        }
        finally
        {
            this.current = null;
            this.Busy = string.Empty;
        }
    }

    // The touch is done, and the work goes on with something the user has to know about.
    public void Continue(string busyText) => this.Busy = Texts.Get(busyText);

    public void Tell(string text) => _ = this.TellAsync(text, isProblem: false);

    public void Warn(string text) => _ = this.TellAsync(text, isProblem: true);

    [RelayCommand]
    public void Cancel() => this.current?.Cancel();

    [RelayCommand]
    public void CloseNotice() => this.Notice = string.Empty;

    // Empty means the user changed their mind; null means a bug that must not be hidden.
    private static string? Explain(Exception exception) => exception switch
    {
        SecurityKeyException { Problem: SecurityKeyProblem.Cancelled } or OperationCanceledException => string.Empty,
        SecurityKeyException { Problem: SecurityKeyProblem.Failed } failed => Texts.Format("key.problem.Failed", failed.Message),
        SecurityKeyException problem => Texts.Get($"key.problem.{problem.Problem}"),
        WrongRecoveryCodeException => Texts.Get("problem.recoveryCode"),
        LinkRefusedException => Texts.Get("problem.link"),
        ImportException import => Texts.Get($"import.problem.{import.Problem}"),
        GnuPGException => Texts.Get("import.problem.GnuPG"),
        BackupDamagedException => Texts.Get("problem.backup"),
        UpdateException => Texts.Get("problem.update"),
        HttpRequestException => Texts.Get("problem.internet"),
        System.Net.Sockets.SocketException or TimeoutException => Texts.Get("problem.network"),
        IOException or UnauthorizedAccessException or CryptographicException or InvalidOperationException or ArgumentException =>
            Texts.Format("problem.other", exception.Message),
        _ => null,
    };

    private async Task TellAsync(string text, bool isProblem)
    {
        this.IsProblem = isProblem;
        this.Notice = text;
        await Task.Delay(isProblem ? NoticeTime * 2 : NoticeTime, CancellationToken.None);
        if (this.Notice == text)
        {
            this.Notice = string.Empty;
        }
    }
}
