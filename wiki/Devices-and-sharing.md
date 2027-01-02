# Devices and sharing

**TL;DR** One device shows a code, the other scans it, both show the same number, done. From then on they sync by themselves whenever they are in the same network. Not at home? Press **Sync now** and scan a code.

## Link your own second device

1. On the device with your vault: **Devices → Link another device → Show code**.
2. On the new device: **Link with my other device**, then scan the code. No camera? Copy the code as text.
3. **Compare the number** on both screens. The same? Confirm on both, then touch your YubiKey on the device with your vault.
4. Unlock the new device with your YubiKey.

The code works once and for three minutes. It is a **secret**: if you copy it, send it only to the device you want to link.

**Not in the same network, or does a firewall block the way?** Press **Connect over the internet** under the code. The code disappears and comes back as soon as it works over the internet too, usually after about a minute. Then scan it. (Once cloudflared is installed, this happens by itself.) The databases arrive the same way, so keep the page open until it says *Everything is the same*. This needs [cloudflared](#sync-over-the-internet), and the code must come from a Windows or Linux computer.

> **Different numbers? Choose "Different".** Then someone is interfering.

## How syncing works

- Devices find each other in the same Wi-Fi or home network, without the internet.
- It works while the app is locked.
- Something new arrived while the list is open? **Show new changes** appears at the bottom right. It needs your YubiKey, because what arrives is encrypted.
- Your devices do not have to meet at the same time. A computer that is usually on passes changes from one phone to the next.
- On a phone, Hinkelstein syncs only while the app is open.
- Did two people change the same field at the same time? Hinkelstein keeps both and asks you which one is right.

## Sync over the internet

For devices in different networks, such as a phone on mobile data. Both must be [linked](#link-your-own-second-device) and unlocked.

1. On the computer: **Devices → Sync now**. A QR code appears.
2. On the phone: **Devices → Sync now**, then scan the code. Both say *Connected*.
3. Changes go both ways. If something was changed on both sides, choose **Keep this** on either device.
4. *Everything is the same*? Close the page. The way through the internet is closed too.

- This needs [cloudflared](https://github.com/cloudflare/cloudflared) by Cloudflare. Hinkelstein offers it the first time, or press **Settings → Connect over the internet → Install cloudflared**. It opens the way for as long as the page is open. No account needed.
- When there is a newer cloudflared, **Update cloudflared to …** appears at the bottom right. Hinkelstein never updates it by itself.
- **The code usually takes about a minute to appear.** Sometimes Cloudflare needs several.
- The person you share with is far away? **Copy code** and send it in a message. It is [no secret](Cryptography#what-goes-through-cloudflare).
- One of the two devices must be a computer with Windows or Linux. Phones only scan.

**Devices** shows who is online, who was last seen when, and which version each device runs. For each of your devices you can choose which databases it gets.

## Share with friends, family and teams

1. Link the other person's device, exactly as above. Both of you already have a vault.
2. Open the database → **Manage database → Share**, and confirm with your YubiKey.

They can now **read and change everything in this database**, and nothing else. Only you can invite others.

## Stop sharing

**Manage database → Stop sharing.** The other person gets nothing new. What they have already seen, they may have kept, so Hinkelstein lists **the passwords you should change** until you have changed them.

## Remove one of your devices

**Devices → Remove.** It gets nothing new and all keys are replaced. **The next time it meets one of your devices, it deletes its copy**, even while both are locked. Until then, **Devices** shows that it still has one.

- For this, Hinkelstein must be open on the removed device, in the same network. Or [go over the internet](#sync-over-the-internet).
- What it has not synced by then is lost, so let it sync before you remove it.
- Its backups in a folder of your choice stay. Delete them yourself.
- A lost device may never connect again. Its copy stays encrypted and opens only with your YubiKey and PIN.
- Changed your mind? Link it again.

## They do not find each other?

- Both must be in the same network, or [go over the internet](#sync-over-the-internet). Guest Wi-Fi often keeps devices apart.
- On Android 17 or newer, Hinkelstein needs the permission **Nearby devices**. It asks when you link a device. Refused it once? The overview has a button for it, or allow it in the settings of your phone.
- Allow Hinkelstein in the firewall, for private networks. It uses port 47474 (TCP and UDP).
