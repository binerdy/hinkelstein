using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

// Talks to the YubiKey directly, for systems without a dialog of their own that can derive secrets.
public sealed class CtapSecurityKey(ICtapConnector connector, IPinPrompt prompt) : ISecurityKey
{
    public Task<ReadOnlyMemory<byte>> CreateCredentialAsync(
        string userName, IReadOnlyList<ReadOnlyMemory<byte>> alreadyEnrolled, CancellationToken cancellation) =>
        this.WithUnlockedKeyAsync(
            toCreate: true,
            (session, protocol, token, _) => session.CreateCredentialAsync(protocol, token, userName, alreadyEnrolled),
            cancellation);

    public Task<SecurityKeySecret> DeriveSecretAsync(
        IReadOnlyList<ReadOnlyMemory<byte>> credentials, ReadOnlyMemory<byte> salt, CancellationToken cancellation) =>
        this.WithUnlockedKeyAsync(
            toCreate: false,
            async (session, protocol, token, firmware) => await session.DeriveSecretAsync(protocol, token, credentials, salt).ConfigureAwait(false) with { Firmware = firmware },
            cancellation);

    private static SecurityKeyProblem ProblemOf(byte status) => status switch
    {
        CtapStatus.CredentialExcluded => SecurityKeyProblem.AlreadyEnrolled,
        CtapStatus.NoCredentials => SecurityKeyProblem.NotEnrolled,
        CtapStatus.OperationDenied or CtapStatus.KeepAliveCancelled => SecurityKeyProblem.Cancelled,
        CtapStatus.PinBlocked or CtapStatus.PinAuthBlocked => SecurityKeyProblem.PinBlocked,
        CtapStatus.PinInvalid => SecurityKeyProblem.WrongPin,
        CtapStatus.PinNotSet => SecurityKeyProblem.NoPinSet,
        _ => SecurityKeyProblem.Failed,
    };

    private static void RequireUsable(CtapInfo info)
    {
        if (!info.CanDeriveSecrets)
        {
            throw new SecurityKeyException(SecurityKeyProblem.NotSupported);
        }

        if (!info.HasPin)
        {
            throw new SecurityKeyException(SecurityKeyProblem.NoPinSet);
        }
    }

    // Asks for the PIN first, so the user holds the key to the phone only once.
    private async Task<T> WithUnlockedKeyAsync<T>(
        bool toCreate, Func<CtapSession, PinProtocol, SecretBytes, string?, Task<T>> work, CancellationToken cancellation)
    {
        int? attemptsLeft = null;
        while (true)
        {
            var pin = await prompt.AskAsync(attemptsLeft, cancellation).ConfigureAwait(false)
                ?? throw new SecurityKeyException(SecurityKeyProblem.Cancelled);
            try
            {
                return await connector.WithKeyAsync(
                    async transport =>
                    {
                        var session = new CtapSession(transport, cancellation);
                        var info = await session.GetInfoAsync().ConfigureAwait(false);
                        RequireUsable(info);
                        using var protocol = await session.AgreeAsync(info.PinProtocol).ConfigureAwait(false);
                        try
                        {
                            using var token = await session.UnlockAsync(protocol, info, pin, toCreate).ConfigureAwait(false);
                            return await work(session, protocol, token, info.Firmware ?? transport.Firmware).ConfigureAwait(false);
                        }
                        catch (CtapException exception) when (exception.Status == CtapStatus.PinInvalid)
                        {
                            attemptsLeft = await session.GetPinAttemptsAsync(info.PinProtocol).ConfigureAwait(false);
                            throw;
                        }
                    },
                    cancellation).ConfigureAwait(false);
            }
            catch (CtapException exception) when (exception.Status == CtapStatus.PinInvalid)
            {
                // The loop asks again and shows how many attempts remain.
            }
            catch (CtapException exception)
            {
                throw ProblemOf(exception.Status) is var problem and not SecurityKeyProblem.Failed
                    ? new SecurityKeyException(problem)
                    : new SecurityKeyException(exception.Message, exception);
            }
        }
    }
}
