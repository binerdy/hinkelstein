# Creates the keys that sign releases. Run it once per YubiKey, so a lost one does not end all updates.
param([string] $Name = 'main')
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot
$keys = Join-Path $HOME ".hinkelstein-release/$Name"
if (Test-Path $keys) { throw "There is already a key in $keys." }

dotnet run --project "$PSScriptRoot/Hinkelstein.Release" -- create-key $keys "$root/src/Hinkelstein.App/release-signers.txt"
if ($LASTEXITCODE -ne 0) { throw 'The YubiKey key was not created.' }

$androidKey = Join-Path $HOME '.hinkelstein-release/android.keystore'
if (-not (Test-Path $androidKey)) {
    Write-Host 'Android needs a key of its own. Choose a long password and keep a copy of the file: without it, phones accept no more updates.'
    keytool -genkeypair -keystore $androidKey -alias hinkelstein -keyalg RSA -keysize 4096 -validity 18250 -dname 'CN=Hinkelstein'
    if ($LASTEXITCODE -ne 0) { throw 'The Android key was not created.' }
}
