using System.Security.Cryptography;
using Hinkelstein.App.Foundation;
using Hinkelstein.App.Frame;
using Hinkelstein.Core.Devices;

namespace Hinkelstein.App.Devices;

internal sealed class LinkQuestions(Workspace workspace) : ILinkDialog
{
    public static async Task<string?> AskForCodeAsync(Workspace workspace)
    {
        if (!await workspace.AskForNetworkAsync())
        {
            return null;
        }

        if (workspace.Platform.CanScanCodes)
        {
            string? scanned = null;
            await workspace.Activity.RunAsync("busy.scan", async cancellation => scanned = await workspace.Platform.ScanCodeAsync(cancellation));
            return scanned is not null && IsUsable(workspace, scanned) ? scanned : null;
        }

        var question = new Question { Title = Texts.Get("link.enter"), Message = Texts.Get("link.enterHelp"), InputLabel = Texts.Get("link.code") };
        return await workspace.AskAsync(question) && IsUsable(workspace, question.Input.Trim()) ? question.Input.Trim() : null;
    }

    public static bool IsTrouble(Exception exception) =>
        exception is LinkRefusedException or IOException or InvalidDataException or InvalidOperationException or CryptographicException
            or OperationCanceledException or System.Net.Sockets.SocketException or System.Text.Json.JsonException;

    public Task<bool> ConfirmAsync(string comparisonCode, string deviceName, string personName, bool isMine, CancellationToken cancellation) =>
        Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => workspace.Dialogs.AskAsync(
            new Question
            {
                Title = isMine ? Texts.Format("link.mine", deviceName) : Texts.Format("link.friend", personName, deviceName),
                Message = Texts.Get("link.compare"),
                Code = comparisonCode,
                Accept = Texts.Get("link.same"),
                Refuse = Texts.Get("link.different"),
            },
            cancellation));

    private static bool IsUsable(Workspace workspace, string code)
    {
        var isUsable = LinkScan.IsLinkCode(code);
        if (!isUsable)
        {
            workspace.Activity.Warn(Texts.Get("link.notACode"));
        }

        return isUsable;
    }
}
