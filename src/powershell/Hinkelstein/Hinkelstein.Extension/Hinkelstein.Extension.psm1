function Get-Secret {
    [CmdletBinding()]
    param([string] $Name, [string] $VaultName, [hashtable] $AdditionalParameters)

    $secret = (& hink get $Name) -join "`n"
    if ($LASTEXITCODE -ne 0) {
        throw "Hinkelstein did not hand over '$Name'."
    }

    ConvertTo-SecureString -String $secret -AsPlainText -Force
}

# Listing everything would tell any script what you own, so only an exact name is confirmed.
function Get-SecretInfo {
    [CmdletBinding()]
    param([string] $Filter, [string] $VaultName, [hashtable] $AdditionalParameters)

    if ([string]::IsNullOrEmpty($Filter) -or [WildcardPattern]::ContainsWildcardCharacters($Filter)) {
        return
    }

    [Microsoft.PowerShell.SecretManagement.SecretInformation]::new(
        $Filter, [Microsoft.PowerShell.SecretManagement.SecretType]::SecureString, $VaultName)
}

function Set-Secret {
    [CmdletBinding()]
    param([string] $Name, [object] $Secret, [string] $VaultName, [hashtable] $AdditionalParameters)

    throw 'Add and change entries in the Hinkelstein app.'
}

function Remove-Secret {
    [CmdletBinding()]
    param([string] $Name, [string] $VaultName, [hashtable] $AdditionalParameters)

    throw 'Delete entries in the Hinkelstein app.'
}

function Test-SecretVault {
    [CmdletBinding()]
    param([string] $VaultName, [hashtable] $AdditionalParameters)

    [bool] (Get-Command hink -ErrorAction SilentlyContinue)
}
