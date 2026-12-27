using System.Security.Cryptography;
using System.Text.Json;
using Hinkelstein.Core.Foundation.Cryptography;
using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Storage;

namespace Hinkelstein.Core.Vaults;

// What this device knows while the vault is locked: who it is and whom it may talk to. No passwords, no database keys.
internal sealed class LocalDevice : IDisposable
{
    private readonly VaultPlace place;
    private readonly Lock gate = new();
    private LocalDeviceState state;

    private LocalDevice(VaultPlace place, LocalDeviceState state)
    {
        this.place = place;
        this.state = state;
        this.Identity = new DeviceIdentity(HybridSigningKey.FromSeed(state.Seed.Span), state.Certificate);
    }

    public DeviceIdentity Identity { get; }

    public string Name => this.state.Name;

    public IReadOnlyList<Link> Links => this.state.Links;

    // Databases the user does not want on this device.
    public IReadOnlyList<string> Declined => this.state.Declined;

    public static LocalDevice Create(VaultPlace place, string name, Func<ReadOnlyMemory<byte>, Certificate> certify)
    {
        var seed = RandomNumberGenerator.GetBytes(KeyDerivation.KeySize);
        using var key = HybridSigningKey.FromSeed(seed);
        var device = new LocalDevice(place, new LocalDeviceState(seed, certify(key.PublicKey), name, [], []));
        device.Save();
        return device;
    }

    public static LocalDevice Load(VaultPlace place)
    {
        var plaintext = place.Protection.Unprotect(File.ReadAllBytes(place.DevicePath));
        return new LocalDevice(place, JsonSerializer.Deserialize(plaintext.Span, VaultJson.Default.LocalDeviceState)!);
    }

    public Link? FindLink(string device) => this.Links.FirstOrDefault(link => link.Device == device);

    public void Rename(string name) => this.Update(current => current with { Name = name });

    public void Decline(string database) =>
        this.Update(current => current with { Declined = [.. current.Declined.Union([database])] });

    public void WelcomeBack(string database) =>
        this.Update(current => current with { Declined = [.. current.Declined.Where(other => other != database)] });

    public void SaveLink(Link link) =>
        this.Update(current => current with { Links = [.. current.Links.Where(other => other.Device != link.Device), link] });

    public void UpdateLink(string device, Func<Link, Link> change) =>
        this.Update(current => current with { Links = [.. current.Links.Select(link => link.Device == device ? change(link) : link)] });

    public void RemoveLink(string device) =>
        this.Update(current => current with { Links = [.. current.Links.Where(link => link.Device != device)] });

    public void Dispose() => this.Identity.Dispose();

    private void Update(Func<LocalDeviceState, LocalDeviceState> change)
    {
        lock (this.gate)
        {
            this.state = change(this.state);
            this.Save();
        }
    }

    private void Save() =>
        SafeFile.Replace(
            this.place.DevicePath,
            this.place.Protection.Protect(JsonSerializer.SerializeToUtf8Bytes(this.state, VaultJson.Default.LocalDeviceState)).Span);
}
