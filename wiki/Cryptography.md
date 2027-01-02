# Cryptography

**TL;DR** Everything is locked with 256-bit random keys. Wherever a quantum computer could help an attacker, two methods work together, a proven one and a post-quantum one. Both would have to be broken.

## The idea in one picture

```
 YubiKey + PIN + touch          recovery code on paper
            \                          /
             v                        v
              ----->  vault key  <-----          new with every change of your YubiKeys
                          |
                          v
                  keys of your vault             your identity, your devices
                          |
              -------------------------
             v            v            v
         Personal       Work        Family       each database has keys of its own
             |            |            |
         entries       entries      entries      each change is encrypted and signed
```

## Which method does what

| Job | Method | Size |
| --- | --- | --- |
| Encrypt | AES-256-GCM | 256 bits |
| Derive keys | HKDF with SHA-512 | 256 bits |
| Lock a key for someone | X25519 **and** ML-KEM-1024 | highest level of the NIST standard |
| Sign | Ed25519 **and** ML-DSA-65 | |
| Open with the YubiKey | FIDO2 `hmac-secret`, with PIN and touch | 256 bits |
| Recovery code | random | 256 bits |
| Fingerprints | SHA-256, SHA-512 | |
| Passkeys | ES256 (P-256) | what every website understands |
| Keys for other apps | HMAC-SHA-256 with a random secret (WebAuthn PRF) | the same key every time, and safe from quantum computers |

ML-KEM (FIPS 203) and ML-DSA (FIPS 204) are the American standards for the time after quantum computers. The code comes from .NET and [Bouncy Castle](https://www.bouncycastle.org). We did not invent an algorithm.

**Passkeys are not ready for quantum computers.** Websites decide which method they accept, and today that is ES256. Inside the vault, a passkey is as well protected as everything else.

## Why two methods at once?

The old ones (X25519, Ed25519) are well understood, but a large quantum computer would break them. The new ones withstand it, but are young. Together, one mistake in one of them is not enough.

This also helps against **"steal now, decrypt later"**: somebody who copies your backup today still cannot open it when quantum computers exist.

AES-256 needs no partner. A quantum computer makes it weaker only in theory; about 128 bits remain, which is out of reach.

## How does the YubiKey open the vault?

A YubiKey cannot do post-quantum encryption itself. It does something simpler that has no such weakness: from a secret that never leaves it and a random number from your vault, it computes a 256-bit answer. This is a hash, not a calculation a quantum computer could reverse.

From this answer Hinkelstein derives a key pair, and the vault key is locked for that key pair. So you can add YubiKeys, and the vault key can change, without every YubiKey being present.

Without PIN and touch, the YubiKey gives no answer. Hinkelstein always asks for the PIN, and a YubiKey without one is refused.

**After every touch, the keys are wiped again.** What stays in memory while the list is open is the list itself, without secrets and without any key. So the next secret, and every change, needs the YubiKey.

**Why no master password?** People can guess passwords, so programs slow the guessing down (Argon2). Here every secret has 256 random bits. There is nothing to guess and nothing to slow down.

## What does each change look like?

- It is encrypted with a **fresh key** made for this one change. So a repeated random number, the classic mistake with AES-GCM, does no harm.
- It is **signed by the device** that made it. Nobody you share with can write in your name.
- It **contains the fingerprint of the change before**. Nobody can remove or reorder something in the middle without being noticed. If something got lost on the way, your devices ask for it again.

The list of your YubiKeys is **signed by you** as well. So nobody who gets at your files can slip in a key of their own.

## What do two devices say to each other?

1. **They agree on a fresh secret**, with X25519 and ML-KEM-1024. It is thrown away afterwards, so recorded traffic stays closed even if a device is stolen later.
2. **They mix in a secret they already share**, from the QR code or from linking. Strangers in your network do not even get an answer.
3. **They prove who they are**, signed and already encrypted.

The pattern is called SIGMA. TLS and IPsec use it too.

When linking, the scanning device knows from the QR code whose key it must meet. The six-digit number shows both people that they really are connected to each other.

What travels over this connection is encrypted already. So your devices can sync while they are locked: they carry closed boxes.

## What goes through Cloudflare?

With **Sync now** and when you link a device over the internet, the same conversation travels through a [Cloudflare tunnel](https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/do-more-with-tunnels/trycloudflare/) if the devices cannot reach each other directly. All three steps above stay the same, so Cloudflare cannot read or change anything.

- **The QR code of Sync now is no secret.** It says only where to knock. Whoever is not linked gets no answer.
- **The QR code for linking is a secret.** Cloudflare never sees it. Whoever cannot prove to know it gets no answer. It works once, and the number on both screens shows whether the right device came.
- Hinkelstein installs only Cloudflare's own program: it compares the fingerprint (SHA-256) with the one on GitHub, takes nothing older than the version it was tested with, and on Windows also requires Cloudflare's signature. It checks the fingerprint again before every start.
- **On Linux, Cloudflare does not sign this program.** There you trust Cloudflare's GitHub account.
- The tunnel gets a new random address each time and ends when you close the page.

## What happens when someone leaves?

If you remove a device, a YubiKey or a person, Hinkelstein makes **new keys**, and everything from then on uses them. Whatever the removed one still writes is ignored. Nobody can take back what someone has already read. That is why you get the list of passwords to change.

## Who may update the app?

Every release carries two signatures: Ed25519, made inside a YubiKey with a touch, and Ed25519 with ML-DSA-65. The public keys are part of your app. More in [Updates](Updates).

## What an attacker sees

| They have… | They see |
| --- | --- |
| a backup file | its date and rough size, how many databases and changes there are, the names you gave your YubiKeys |
| your switched-on phone or computer, list closed | the same. No titles, no user names, no passwords |
| your switched-on phone or computer, list open | names, user names, websites, public keys, certificates. No passwords, no notes, no keys |
| your Wi-Fi | that devices with Hinkelstein exist |
| Cloudflare, during **Sync now** and linking over the internet | the internet addresses of both devices, when and how much they sync |
| your YubiKey without the PIN | nothing. After eight attempts it is blocked for good |
| your YubiKey **and** the PIN **and** a device or backup | everything. Never keep the PIN with the YubiKey |

## Please check us

The source code is open, and the important parts are short: [Cryptography](https://github.com/binerdy/hinkelstein/tree/main/src/Hinkelstein.Core/Foundation/Cryptography), [Networking](https://github.com/binerdy/hinkelstein/tree/main/src/Hinkelstein.Core/Foundation/Networking), [Keys](https://github.com/binerdy/hinkelstein/tree/main/src/Hinkelstein.Core/Keys). An independent review is [still missing](Limits#not-reviewed-by-others-yet).
