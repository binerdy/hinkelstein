using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Foundation.Records;

namespace Hinkelstein.Core.Vaults;

internal sealed record OwnDevice(DeviceIdentity Identity, StampClock Clock);
