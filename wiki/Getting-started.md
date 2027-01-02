# Getting started

## You need

- **Two YubiKeys**, series 5 or newer. One for every day, one in a safe place. With only one, a broken YubiKey leaves you with nothing but the paper code.
- **A PIN on each YubiKey.** Set it in the Yubico Authenticator app, or in Windows under *Settings → Accounts → Sign-in options → Security key*.
- **Pen and paper.**

For a phone, choose a YubiKey with NFC or USB-C.

## Install

Get the file for your device from the [releases](https://github.com/binerdy/hinkelstein/releases).

| Device | File | First start |
| --- | --- | --- |
| Windows | `Hinkelstein-win-Setup.exe` | Windows warns about an unknown publisher: *More info → Run anyway* |
| Android | `Hinkelstein.apk` | Allow your browser to install apps |
| Linux | `Hinkelstein-linux.AppImage` | Make it executable. Your user needs access to the YubiKey (package `libfido2` brings the rule) |

macOS and iPhone are planned. See [Limits](Limits).

## Create your vault

1. Choose **Start with a new vault**.
2. Enter your name (people you share with see it) and a name for the device.
3. Enter your PIN and touch the YubiKey. It asks twice: once to register it, once to prove that it works.
4. **Write the recovery code on paper.** Hinkelstein never shows it again. To check, it asks for the last four characters. Take your time: the page stays open for 15 minutes. Missed it? The overview offers you a new one.

> Do not photograph the recovery code and do not store it on a computer. It opens everything without a YubiKey.

## Do these two things right away

- **YubiKeys → Add**: your second YubiKey.
- **Settings → Backup → Choose folder**: from now on Hinkelstein [backs up by itself](Backup-and-import).

## Databases, groups, entries

- A **database** is a folder with its own keys, for example *Personal*, *Family*, *Team*. You share whole databases, so make one per group of people.
- An **entry** is a login, a note, a certificate, a key pair, an API key or the recovery key of another app. (The recovery code of Hinkelstein itself belongs on paper.) Every entry can hold files, up to 100 MB each.
- A **group** is a word you type on an entry. Entries with the same word stand together under that word; those without one come last. Tap a group at the top to see only that one.

The overview shows for every database when it was last opened and changed, which of your devices have it, and with whom it is shared.

## New passwords

**Generate** makes a password by the rules of the database: 24 characters unless you change it under **Manage database**.

A website wants something special? Open **Advanced** below the button. What you set there counts for this one password only.

## Who did what?

Every entry has a **history**: who created, changed, viewed, copied or used it, on which device, and when. People appear with the name from their settings. Without a name you see a short ID that comes from their key, so nobody can pretend to be someone else.

## The list stays open, the secrets do not

Touch your YubiKey once and the list opens: names, groups, user names, websites, public keys and certificates. **Everything secret needs PIN and touch again.**

| Without the YubiKey | With PIN and touch |
| --- | --- |
| search, open an entry, copy a user name, a website, a public key or a thumbprint | see or copy passwords, notes, private keys, recovery keys and files |
| sync and back up | sign, fill in a login |
| | add, change, delete, share |

- **One touch opens one entry.** It closes when you leave it, or after one minute without use (you can choose up to five under **Settings**).
- **Changing an entry takes two touches:** one to open it, one to save. A form nobody uses closes without saving.
- **The list closes when the screen locks**, when you press **Lock**, and when you quit. Switching to another app leaves it open.
- **On Linux**, Hinkelstein cannot tell when the screen locks. There the list also closes after the time without use.
- **Opened with the recovery code?** Then there is no YubiKey to ask, so everything is open until it locks: after the time without use, when the screen locks, or on a phone when you switch to another app.

Even when the list is closed, Hinkelstein syncs and backs up, because it needs no secrets for that. A forgotten question is cancelled after three minutes.
