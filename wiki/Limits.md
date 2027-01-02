# Limits

What Hinkelstein cannot do, so you can decide for yourself.

## Not there yet

- **No iPhone app.** iPhones are planned; Apple asks for a paid developer account.
- **No macOS release.** The app itself runs, but it cannot talk to a YubiKey there yet.
- **On Linux with Wayland** there is no typing into other programs, only with X11.
- **On a phone, syncing needs the app to be open.**
- **Over the internet, devices sync only while "Sync now" is open on both**, and one of them must be a Windows or Linux computer.
- **Linking over the internet** works only with a code shown by a Windows or Linux computer.
- **Passkeys** need Android 14 or a browser with the extension. Suggestions inside the login field, like the browser's own passkeys show, are not there.
- **Windows warns on the first start**, because the installer has no paid certificate.

## Not planned

- **No TOTP codes.** Password and second factor in the same place is only one factor. Register your YubiKey with the website instead.
- **No fingerprint, no face, no PIN of the phone.** Whether the security chip of a phone could be an option one day is [being examined](https://github.com/binerdy/hinkelstein#roadmap).
- **No readable export.**
- **No server.** Nobody can reset anything for you.

## What no password manager can prevent

- **Malware on your computer while you use it.** It can read what you type, copy or fill in. Every secret needs a touch, and a request from a browser or a program releases one entry only. But at the moment you touch, malware could take more than you asked for.
- **Someone at your unlocked computer or phone.** They can read the list: names, user names and websites, but no secret. Lock the screen when you leave.
- **Traces in memory.** Hinkelstein wipes its keys at once. Text that was on the screen can stay in the memory of the computer for a while.
- **People you shared with.** They can keep what they have seen.
- **You, saving an attachment.** That copy is not encrypted. Hinkelstein tells you before.

## Not reviewed by others yet

Hinkelstein uses well-known algorithms and copies well-known patterns, but **no independent expert has checked it yet**. Until then, keep a second way into your most important accounts. Found something? Please report it [privately](https://github.com/binerdy/hinkelstein/security).
