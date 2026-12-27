using Hinkelstein.Core.Foundation.SecurityKeys.Ctap;

namespace Hinkelstein.Android.SecurityKeys;

internal interface IKeyConnection : IDisposable
{
    ICtapTransport Transport { get; }

    Task OpenAsync(CancellationToken cancellation);
}
