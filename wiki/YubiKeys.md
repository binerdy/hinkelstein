# YubiKeys

**TL;DR** One YubiKey opens all your databases. Always have two. Lost one? Remove it, buy another, add it.

| I want to… | Do this |
| --- | --- |
| add a YubiKey | **YubiKeys → Add**. First confirm with one that works, then use the new one |
| replace a lost one | **YubiKeys → Remove**, then **Add** the new one |
| renew its secret | **YubiKeys → Renew its secret**. The old secret works until the new one has proven itself |
| see its firmware | It is written next to the YubiKey |
| get a new recovery code | **YubiKeys → Create a new recovery code**. The old one stops working |

A new or removed YubiKey counts on your other devices as soon as they have synced.

## Good to know

- **Eight wrong PINs block a YubiKey for good.** After three wrong ones in a row you must unplug it first. The *Reset FIDO* function of a YubiKey also makes it useless for your vault. Add it again afterwards.
- **There is no way around the PIN.** No fingerprint, no face, no "remember me".
- **Older backups still open with a removed YubiKey.** If someone could have both the YubiKey *and* its PIN *and* an old backup, delete the old backups and change your important passwords.
- **Firmware cannot be updated.** That is a safety feature of YubiKeys. Every YubiKey from firmware 5.2 works. If you buy one, take 5.7 or newer.
- Your vault takes no space on the YubiKey. The same YubiKey keeps working for websites.
