# Updates

**TL;DR** Hinkelstein looks for a new version once a day and tells you. It installs only what the developer has signed by hand with a YubiKey, and only when you say so.

- The installed version is at the bottom right: date and build number, for example `2026-12-27.17`.
- **Devices** shows which version your other devices run.
- When there is a new version, **Update to …** appears next to the version. Press it to download and install. Android asks once more. Your vault stays where it is.
- You can also look yourself under **Settings → Check for updates**, or turn the daily look off there.
- cloudflared, the helper for [connecting over the internet](Devices-and-sharing#sync-over-the-internet), has its own button. The daily look covers it too, if it is installed.

## Why GitHub alone cannot send you anything

GitHub builds every release from the public source code, but only as a **draft**. The developer then signs it on their own computer. Your app refuses

- a file without **both** signatures, the one from the YubiKey and the post-quantum one,
- a file that was changed after signing,
- a version older than yours.

So somebody who breaks into the GitHub account still cannot send you an update.

## For the developer

Once, with PowerShell 7:

```powershell
./tools/create-signing-key.ps1
```

It creates the signing key on your YubiKey and the Android key, and adds the public keys to `release-signers.txt`. Commit that file. Repeat with `-Name spare` and your second YubiKey, or a lost YubiKey ends all updates. Keep a copy of `android.keystore`.

For each release:

1. Merge `develop` into `main`. GitHub builds a draft.
2. Sign and publish it:

```powershell
./tools/sign-release.ps1 -Tag 2026-12-27.17
```

You need [`gh`](https://cli.github.com), the Android build tools and your YubiKey.

Is the Android key in Hinkelstein? Then add the title of its entry, for example `-AndroidKey "Hinkelstein Android key"`, and [no password or file is needed](Signing-for-programs). The release itself is always signed directly by the YubiKey, never through Hinkelstein: a hacked app must not be able to sign its own update.
