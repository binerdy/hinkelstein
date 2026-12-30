# When things go wrong

## I lost a YubiKey

Without your PIN it is useless to the finder, so there is no panic.

1. Unlock with your **other YubiKey**.
2. **YubiKeys → Remove** the lost one. All keys are replaced.
3. Buy a new one and **Add** it.

## I lost all my YubiKeys

1. Get your **recovery code** and choose **Use recovery code** on the lock screen.
2. Add a new YubiKey at once.
3. Remove the old ones and create a new recovery code.

## I lost my YubiKeys *and* the recovery code

Then nobody can open the vault. Not you, not us. There is no back door. Please check today where your paper is.

## I lost my phone or my computer

1. On another device: **Devices → Remove**.
2. That is all. The vault on it is encrypted, and it opens only with your YubiKey. Should the device ever connect to yours again, it deletes its copy.

## My only device is broken

Install Hinkelstein on a new one, choose **Restore a backup** and touch your YubiKey.

## Someone should no longer see my passwords

**Manage database → Stop sharing**, then change the passwords Hinkelstein lists.

## I have not written down my recovery code

**YubiKeys → Create a new recovery code.** Have pen and paper ready. The old code stops working.

## Someone may know my recovery code

**YubiKeys → Create a new recovery code.** Then delete old backups, because they still open with the old code.

## A database is damaged

The overview tells you so. The others still work. **Import** your newest [backup](Backup-and-import). If you have other devices, wait until they are *Online* before you change anything, so this one catches up first.

## Hinkelstein refuses an update

Good! Then its signature is wrong. Do not install that file from elsewhere. [Open an issue](https://github.com/binerdy/hinkelstein/issues).

## I deleted an entry

**Recycle bin → Restore.** If you have emptied it, look into a [backup](Backup-and-import).
