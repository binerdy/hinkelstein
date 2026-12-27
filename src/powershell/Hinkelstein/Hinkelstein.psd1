@{
    ModuleVersion     = '1.0.0'
    GUID              = '5b0f3a3e-6c1e-4b0f-9d57-2f5a4f0c7e11'
    Author            = 'binerdy'
    Description       = 'Lets Get-Secret read from Hinkelstein. Every call needs your YubiKey.'
    PowerShellVersion = '5.1'
    NestedModules     = @('Hinkelstein.Extension')
    FunctionsToExport = @()
    CmdletsToExport   = @()
    PrivateData       = @{ PSData = @{ Tags = @('SecretManagement'); LicenseUri = 'https://github.com/binerdy/hinkelstein/blob/main/LICENSE' } }
}
