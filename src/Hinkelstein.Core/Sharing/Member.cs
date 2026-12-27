using Hinkelstein.Core.Foundation.Identity;

namespace Hinkelstein.Core.Sharing;

public sealed record Member(Certificate Certificate, string DeviceName)
{
    public string Device => this.Certificate.Device;

    public string Person => this.Certificate.Person;
}
