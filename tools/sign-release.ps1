# Signs the draft that GitHub built and publishes it. Needs gh, the Android build tools and your YubiKey.
# With -AndroidKey, the title of an entry, the Android key stays in the running Hinkelstein. Without, android.keystore is used.
param([Parameter(Mandatory)] [string] $Tag, [string] $Key = 'main', [string] $AndroidKey)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

# Java no longer lets apksigner load a PKCS#11 library itself, so Java has to load it at the start.
function Invoke-HinkelsteinApkSigner($Tools, $Title, $Source, $Target) {
    $library = "$env:LOCALAPPDATA/Hinkelstein/current/hinkelstein-pkcs11.dll"
    if (-not (Test-Path $library)) { throw "Install Hinkelstein first: $library is missing." }

    $javaHome = ((java -XshowSettings:properties -version 2>&1) -match 'java\.home')[0] -replace '.*=\s*'
    $slot = (Select-String "$javaHome/conf/security/java.security" -Pattern '^security\.provider\.(\d+)=SunPKCS11').Matches[0].Groups[1].Value
    $folder = New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid()))
    try {
        "name = Hinkelstein`nlibrary = $($library -replace '\\', '/')" | Set-Content "$folder/library.cfg"
        "security.provider.$slot=SunPKCS11 $("$folder/library.cfg" -replace '\\', '/')" | Set-Content "$folder/java.properties"
        java "-Djava.security.properties=$folder/java.properties" -jar "$Tools/lib/apksigner.jar" sign --ks NONE --ks-type PKCS11 --ks-pass pass:none --ks-key-alias $Title --out $Target $Source
    }
    finally {
        Remove-Item $folder -Recurse
    }
}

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
    if ($AndroidKey) {
        Invoke-HinkelsteinApkSigner $tools $AndroidKey $aligned "$release/Hinkelstein.apk"
    }
    else {
        & "$tools/apksigner" sign --ks "$keys/android.keystore" --out "$release/Hinkelstein.apk" $aligned
    }

    Remove-Item $aligned, $unsigned, "$release/*.idsig"
}

dotnet run --project "$PSScriptRoot/Hinkelstein.Release" -- sign $Tag $release "$keys/$Key" "$root/src/Hinkelstein.App/release-signers.txt"

gh release upload $Tag "$release/Hinkelstein.apk" "$release/release.json" "$release/release.json.sig" "$release/release.json.pqsig" --repo $repository --clobber
gh release delete-asset $Tag 'Hinkelstein-unsigned.apk' --repo $repository --yes
gh release edit $Tag --repo $repository --draft=false --latest
