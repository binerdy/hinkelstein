# Backup and import

## Backup

**TL;DR** Choose a folder once. Everything else happens by itself.

- At most once a day, and only if something changed, Hinkelstein writes **one encrypted file** and checks that it can be read. The last ten stay.
- A USB stick, a network drive or a synced folder is best. Whoever finds the file sees no titles and no passwords, only [outward things](Cryptography#what-an-attacker-sees) such as its date.
- It opens only with your YubiKeys or your recovery code.
- **No backup yet, or none for a week?** The overview tells you. A phone keeps quiet if it syncs with another device of yours.

**Restore:** on a new installation choose **Restore a backup**, then the file, then touch your YubiKey.

## Export databases

**Overview → Export** writes the databases you tick into one encrypted file. **Import** next to it reads it again and asks for the YubiKey twice: once for your vault, once for the file. **Settings → Exports and imports** sets the folder where both start.

There is no readable export, on purpose. A file with all your passwords is exactly what an attacker wishes for.

## Move over from another password manager

**Overview → Import**, then choose the file or folder. Hinkelstein lists everything it finds. **Untick what should stay behind**, and choose whether the rest goes into a new database or one you have.

| From | Export it as |
| --- | --- |
| KeePass, KeePassXC | nothing to do, take the `.kdbx` file |
| Bitwarden | `.json`, not encrypted |
| Chrome, Edge, Firefox, Safari | `.csv` |
| pass, gopass (computer only) | nothing to do, take the folder of your store |

Afterwards **delete the exported file and empty the recycle bin.** Your passwords are readable in it. The `.kdbx` file is encrypted, so it is less urgent.

**pass and gopass:** Hinkelstein asks the `gpg` on your computer to decrypt the entries you ticked, and only those. Your GPG key stays with `gpg`, which may ask for its passphrase or a touch. The first line becomes the password, lines such as `user:` and `url:` fill their fields, and the rest becomes the note. Stores encrypted with `age` cannot be read.

Passkeys come along from Bitwarden. One-time codes (TOTP) do not, and neither do passkeys that a website would no longer accept. Hinkelstein tells you which entries had one. Where a website offers it, register your YubiKey there directly. That is safer than a one-time code.
