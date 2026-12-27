using Hinkelstein.Core.Foundation.Identity;

namespace Hinkelstein.Core.Devices;

// A device without a vault has no certificate yet; it asks to become one of the other person's devices.
internal sealed record LinkIntroduction(string DeviceName, string PersonName, Certificate? Certificate);
