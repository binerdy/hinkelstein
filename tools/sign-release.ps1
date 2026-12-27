# Signs the draft that GitHub built and publishes it. Needs gh, the Android build tools and your YubiKey.
param([Parameter(Mandatory)] [string] $Tag, [string] $Key = 'main')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$root = Split-Path $PSScriptRoot
$keys = Join-Path $HOME '.hinkelstein-release'
$release = Join-Path $root "releases/$Tag"
$repository = 'binerdy/hinkelstein'

New-Item -ItemType Directory $release -Force | Out-Null
gh release download $Tag --repo $repository --dir $release --clobber
Remove-Item "$release/release.json*"

$unsigned = "$release/Hinkelstein-unsigned.apk"
if (Test-Path $unsigned) {
    $sdk = $env:ANDROID_HOME ?? "${env:ProgramFiles(x86)}/Android/android-sdk"
    $tools = Get-ChildItem "$sdk/build-tools" | Sort-Object { [version]($_.Name -replace '-.*') } | Select-Object -Last 1
    $aligned = "$release/aligned.apk"
    & "$tools/zipalign" -f -P 16 4 $unsigned $aligned
    & "$tools/apksigner" sign --ks "$keys/android.keystore" --out "$release/Hinkelstein.apk" $aligned
    Remove-Item $aligned, $unsigned, "$release/*.idsig"
}

dotnet run --project "$PSScriptRoot/Hinkelstein.Release" -- sign $Tag $release "$keys/$Key" "$root/src/Hinkelstein.App/release-signers.txt"

gh release upload $Tag "$release/Hinkelstein.apk" "$release/release.json" "$release/release.json.sig" "$release/release.json.pqsig" --repo $repository --clobber
gh release delete-asset $Tag 'Hinkelstein-unsigned.apk' --repo $repository --yes
gh release edit $Tag --repo $repository --draft=false --latest
