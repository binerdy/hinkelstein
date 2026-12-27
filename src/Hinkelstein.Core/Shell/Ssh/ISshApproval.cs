namespace Hinkelstein.Core.Shell.Ssh;

public interface ISshApproval
{
    // Asks the user and the YubiKey. An empty list means no.
    Task<IReadOnlyList<SshIdentity>> OpenAsync(CancellationToken cancellation);

    Task NoteUseAsync(SshIdentity identity, CancellationToken cancellation);
}
