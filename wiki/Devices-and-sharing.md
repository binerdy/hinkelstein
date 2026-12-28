# Devices and sharing

**TL;DR** One device shows a code, the other scans it, both show the same number, done. From then on they sync by themselves whenever they are in the same network.

## Link your own second device

1. On the device with your vault: **Devices → Link a device → Show code**.
2. On the new device: **Link with my other device**, then scan the code. No camera? Copy the code as text.
3. **Compare the number** on both screens. The same? Confirm on both.
4. Unlock the new device with your YubiKey.

The code works once and for three minutes.

> **Different numbers? Choose "Different".** Then someone is interfering.

## How syncing works

- Devices find each other in the same Wi-Fi or home network. Nothing goes over the internet.
- It works while the app is locked.
- Your devices do not have to meet at the same time. A computer that is usually on passes changes from one phone to the next.
- On a phone, Hinkelstein syncs only while the app is open.
- Did two people change the same field at the same time? Hinkelstein keeps both and asks you which one is right.

**Devices** shows who is online, who was last seen when, and which version each device runs. For each of your devices you can choose which databases it gets.

## Share with friends, family and teams

1. Link the other person's device, exactly as above. Both of you already have a vault.
2. Open the database → **Manage database → Share**, and confirm with your YubiKey.

They can now **read and change everything in this database**, and nothing else. Only you can invite others.

## Stop sharing

**Manage database → Stop sharing.** The other person gets nothing new. What they have already seen, they may have kept, so Hinkelstein lists **the passwords you should change** until you have changed them.

## Remove one of your devices

**Devices → Remove.** It gets nothing new and all keys are replaced. Whatever is still on it stays encrypted.

## They do not find each other?

- Both must be in the same network. Guest Wi-Fi often keeps devices apart.
- Allow Hinkelstein in the firewall, for private networks. It uses port 47474 (TCP and UDP).
