using Hinkelstein.Core.Foundation.Cryptography;

namespace Hinkelstein.Core.Foundation.Identity;

internal sealed class DeviceIdentity(HybridSigningKey key, Certificate certificate) : IDisposable
{
    public HybridSigningKey Key => key;

    public Certificate Certificate => certificate;

    public string Id { get; } = certificate.Device;

    public string Person { get; } = certificate.Person;

    public void Dispose() => key.Dispose();
}
