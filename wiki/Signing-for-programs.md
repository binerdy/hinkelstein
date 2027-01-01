# Signing for programs

**TL;DR** Programs that can sign with a smart card can sign with Hinkelstein. They get the signature, never the key.

The standard behind it is called PKCS#11. Tried with Java (`keytool`, `jarsigner`) and Android's `apksigner` on Windows. Others that speak PKCS#11 should work too.

## Prepare the key

1. **New entry → Key pair.**
2. Do you have a keystore already (`.keystore`, `.p12`, `.pfx`)? Choose **Load from file** and enter its password. Otherwise create a new key, then choose **Create a certificate**.
3. Turn on **Use only, never show**, and save.

Only keys **with a certificate** can be used this way. Your SSH keys stay out of reach.

**A certificate ends one day.** Its entry says when, and from 30 days before that the overview warns you. This holds for every certificate in Hinkelstein, but not for one inside an attached file.

> Imported a key? Keep a backup of your vault before you delete the old file.

## What happens when a program asks

1. Hinkelstein shows which program asks. Allow it only if you have just started it yourself.
2. Enter your PIN and touch the YubiKey.
3. Hinkelstein asks once more, now with the name of the key.

This is good for **one run of the program**, for at most 5 minutes and 20 signatures. Every signature is in the history of the entry.

> **Hinkelstein cannot show you what is signed.** The program sends only a fingerprint of it.

## Choose the key by its certificate

Set the variable `HINKELSTEIN_SIGNING_CERTIFICATE` to the SHA-256 thumbprint of the certificate. You copy it with the fingerprint button **SHA-256** next to the entry. (The button **SHA-1** gives the one Windows calls thumbprint.) The program then sees only this key, whatever its entry is called. Good for scripts, and for programs that cannot choose between keys.

## Java

Create a file `hinkelstein.cfg`. `hink pkcs11` prints the path of the library:

```
name = Hinkelstein
library = C:/Users/obelix/AppData/Local/Hinkelstein/current/hinkelstein-pkcs11.dll
```

```powershell
jarsigner -keystore NONE -storetype PKCS11 -protected -providerClass sun.security.pkcs11.SunPKCS11 -providerArg hinkelstein.cfg app.jar "My release key"
```

The last part is the title of the entry. Does a program insist on a PIN? Type anything. Hinkelstein asks for the real one itself.

## Android

`apksigner` cannot load the library with a current Java, so Java has to do it. Create a file `java.properties` next to `hinkelstein.cfg`:

```
security.provider.13=SunPKCS11 C:/path/to/hinkelstein.cfg
```

13 is the number of `SunPKCS11` in the file `conf/security/java.security` of your Java. On Windows it is usually 13.

```powershell
java "-Djava.security.properties=java.properties" -jar "$env:ANDROID_HOME/build-tools/37.0.0/lib/apksigner.jar" sign --ks NONE --ks-type PKCS11 --ks-pass pass:none --ks-key-alias "My release key" --out app-signed.apk app.apk
```

## What it signs with

| Key | Signatures |
| --- | --- |
| RSA from 2048 bits | PKCS#1 and PSS with SHA-256, SHA-384 or SHA-512 |
| P-256, P-384, P-521 | ECDSA with the same hashes |
| Ed25519 | Ed25519 |

Older hashes such as SHA-1 are refused. **None of these is safe against quantum computers.** The programs that check such signatures do not understand newer ones yet.

You can turn this off in the settings: **Sign for other programs**.
