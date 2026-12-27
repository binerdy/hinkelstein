using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Devices;

namespace Hinkelstein.App.Devices;

public sealed record DeviceRow(LinkedDevice Device, bool IsOnline, bool IsThisDevice, IReadOnlyList<string> DatabaseNames)
{
    public string Name => this.Device.Name;

    public string Owner => this.Device.PersonName.Length > 0 ? this.Device.PersonName : this.Device.ShortId;

    public string Status => this.IsThisDevice || this.IsOnline ? Texts.Get("device.online") : Texts.Format("device.lastSeen", Texts.Ago(this.Device.LastSeen));

    public string Version
    {
        get
        {
            if (this.IsThisDevice)
            {
                return AppVersion.Installed;
            }

            return this.Device.AppVersion.Length > 0 ? this.Device.AppVersion : Texts.Get("device.versionUnknown");
        }
    }

    public bool HasOldVersion => !this.IsThisDevice && this.Device.AppVersion.Length > 0 && this.Device.AppVersion != AppVersion.Installed;

    public string Databases => this.DatabaseNames.Count > 0 ? string.Join(", ", this.DatabaseNames) : Texts.Get("device.noDatabases");

    public bool IsOnlineOrHere => this.IsOnline || this.IsThisDevice;

    public bool CanChooseDatabases => this.Device.IsMine && !this.IsThisDevice;

    public bool CanRemove => !this.IsThisDevice;
}
