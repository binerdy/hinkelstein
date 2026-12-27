using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Shell.Ssh;

public interface ISshApproval
{
    // Asks the user and the YubiKey, then keeps the vault open while the conversation runs. False means no.
    Task<bool> OpenAsync(Func<OpenVault, Task> conversation, CancellationToken cancellation);
}
