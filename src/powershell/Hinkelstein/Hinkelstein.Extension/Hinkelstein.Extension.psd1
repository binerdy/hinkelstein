@{
    ModuleVersion     = '1.0.0'
    GUID              = 'a2d6e2b1-1d0c-4c43-8a61-0c1f1c8f7a42'
    RootModule        = 'Hinkelstein.Extension.psm1'
    RequiredModules   = @('Microsoft.PowerShell.SecretManagement')
    FunctionsToExport = @('Get-Secret', 'Get-SecretInfo', 'Set-Secret', 'Remove-Secret', 'Test-SecretVault')
}
