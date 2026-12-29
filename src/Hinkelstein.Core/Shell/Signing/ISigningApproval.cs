using Hinkelstein.Core.Vaults;

namespace Hinkelstein.Core.Shell.Signing;

public interface ISigningApproval
{
    // Asks the user and the YubiKey, then keeps the vault open while the conversation runs. False means no.
    Task<bool> OpenAsync(string purpose, Func<OpenVault, Task> conversation, CancellationToken cancellation);

    // Only now is it known which key the program picked.
    Task<bool> AllowAsync(string keyTitle, CancellationToken cancellation);
}
