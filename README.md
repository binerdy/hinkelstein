# Hinkelstein

A password manager without a server. Only your YubiKey opens it, and it is ready for quantum computers.

- **YubiKey every time** – PIN and touch for every login that leaves the vault. No master password, no fingerprint, no back door.
- **No account, no cloud** – your phone and your computers sync directly with each other, even while they are locked. On the road, scan a QR code and they sync over the internet, still encrypted from end to end.
- **Passkeys** – kept in the vault, on all your devices, and used only after a touch.
- **Share with friends, family and teams** – a whole database at a time. Take it back, and Hinkelstein lists the passwords to change.
- **Fills in logins** – in Android apps and browsers, on your computer with a browser extension that checks the address.
- **For developers** – `hink`, PowerShell SecretManagement, an SSH agent and signing for other programs (PKCS#11), so secrets stay out of scripts and history.
- **More than logins** – notes, certificates, key pairs and files, with a history of who used what and when.
- **Backs itself up** – encrypted, once a day, into a folder you choose.
- **Updates you can trust** – signed by hand with a YubiKey and a post-quantum key.
- **Light and dark, English and German.**

**[How to use it](https://github.com/binerdy/hinkelstein/wiki)** ·
[Cryptography](https://github.com/binerdy/hinkelstein/wiki/Cryptography) ·
[Limits](https://github.com/binerdy/hinkelstein/wiki/Limits)

> No independent expert has reviewed Hinkelstein yet. Until then, keep a second way into your most important accounts.

## Install

Download the file for your system from the [releases](https://github.com/binerdy/hinkelstein/releases): Android, Windows (x64)
or Linux (x64). You need a YubiKey 5 or newer, better two.

## Roadmap

**Next**
- Choose what to import: see everything in the file as a list and tick the entries you want
- Import from `pass` and `gopass`
- iPhone app
- macOS release with the YubiKey
- Android app in the Google Play Store
- A review by an independent security expert

**Later**
- Security keys of other makers, such as Token2. Hinkelstein already speaks the open standard FIDO2, so this needs testing, not a new way in for each key.

**Being examined first**
- The security chip of an Android phone as an option, off by default. It comes only if it is secure enough.

Until then, only a YubiKey opens the vault. What is left out on purpose: [Limits](https://github.com/binerdy/hinkelstein/wiki/Limits#not-planned).

## Build

You need the .NET SDK from [global.json](global.json). On Windows, run the scripts in Git Bash.

```bash
bash tools/check.sh                                                        # everything except Android, with all tests
dotnet workload install android                                            # once
dotnet build src/Hinkelstein.Android/Hinkelstein.Android.csproj            # the Android app
```

`HINKELSTEIN_DATA` lets the desktop app use another folder, so you can try things without touching your own vault.

How the code is organised and why: [openspec/project.md](openspec/project.md).

## Report a security problem

Please [privately](https://github.com/binerdy/hinkelstein/security), not as an issue.
