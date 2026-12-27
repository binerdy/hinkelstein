namespace Hinkelstein.Core.Vaults;

// The recovery code is shown once and stored nowhere.
public sealed record NewVault(Vault Vault, OpenVault Open, string RecoveryCode);
