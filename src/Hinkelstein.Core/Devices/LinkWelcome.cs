using Hinkelstein.Core.Foundation.Identity;
using Hinkelstein.Core.Keys;

namespace Hinkelstein.Core.Devices;

internal sealed record LinkWelcome(bool IsAgreed, Certificate? NewCertificate = null, VaultLock? VaultLock = null);
