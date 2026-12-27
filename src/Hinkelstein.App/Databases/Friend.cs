using Hinkelstein.App.Foundation;

namespace Hinkelstein.App.Databases;

public sealed record Friend(string Device, string Name, bool IsMember)
{
    public string Action => Texts.Get(this.IsMember ? "sharing.stop" : "sharing.share");
}
