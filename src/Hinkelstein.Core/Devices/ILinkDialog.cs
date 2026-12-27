namespace Hinkelstein.Core.Devices;

public interface ILinkDialog
{
    // Both people compare the number and only then agree.
    Task<bool> ConfirmAsync(string comparisonCode, string deviceName, string personName, bool isMine, CancellationToken cancellation);
}
