namespace Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

public interface ICtapConnector
{
    // Waits until the user plugs in the YubiKey or holds it to the phone, runs the work and lets go of the key again.
    Task<T> WithKeyAsync<T>(Func<ICtapTransport, Task<T>> work, CancellationToken cancellation);
}
