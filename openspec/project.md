# Project Context

## Purpose
Hinkelstein is a password manager without a server. Security comes first; if something is convenient but less secure,
it stays out (TOTP, fingerprint unlock, readable exports).

## Tech Stack
- .NET 11, C# latest, nullable enabled; warnings as errors, StyleCop and Sonar, `BannedSymbols.txt`
- Avalonia for all platforms, CommunityToolkit.Mvvm
- BouncyCastle for ML-KEM, ML-DSA, X25519 and Ed25519; .NET for everything else
- xUnit v3 on Microsoft.Testing.Platform; Velopack for desktop releases

## Projects
- `src/Hinkelstein.Core` – vault, sync, sharing, backups, import, shell protocol, updates. No user interface.
- `src/Hinkelstein.App` – all pages and texts, the same on every platform.
- `src/Hinkelstein.Desktop`, `src/Hinkelstein.Android` – what only that platform can do, behind `IPlatform`.
- `src/Hinkelstein.Cli` – `hink`, also the native host of the browser extension.
- `src/browser`, `src/powershell` – the extensions.
- `tools/Hinkelstein.Release` – signs releases.
- `wiki/` – the published wiki. A push to `develop` publishes it, so never edit it on GitHub.

## Structure
Features sit at the top and read like the thing a person does; `Foundation` below knows nothing about them.

- In Core: `Sharing`, `Devices`, `Backups`, `Importing`, `Shell`, `Filling`, `Updates` → `Passwords`, `Keys`, `Vaults` → `Foundation`.
- In App: one folder per page or feature → `Frame` (navigation, locking) → `Foundation`.
- A folder is named after a feature, never after a kind of class. No `Services`, `Helpers`, `ViewModels`.

## Code
- CUPID: composable, does one thing, predictable, idiomatic, named in the language of the domain.
- Names say it. Comments only for a reason the code cannot show, two lines at most.
- One type per file. Tests are sentences: `A_removed_friend_reads_nothing_new`.
- Texts live in `Texts/en.json` and `Texts/de.json`; another language is another file with the same keys.
- Renames with `git mv` in a commit of their own.

## Decisions

### The YubiKey opens the vault, nothing else does
FIDO2 `hmac-secret` with PIN and touch. The answer becomes a hybrid key pair, and the vault key is sealed for it. So keys
can be added and replaced without every YubiKey being present.

### The list stays open, the keys do not
After every touch the vault rests: what may stay is an allowlist (names, user names, websites, public halves), every key is
wiped, and writing is refused. Each secret and each change wakes it for one deed. The list closes when the screen locks, or
after the idle time where the platform cannot tell. The recovery code is the exception: no YubiKey is there to ask again.

### One release, one touch
A request from autofill, browser, `hink` or SSH opens the vault for one entry and leaves it locked.
Destructive actions and exports take a `Confirmation`, which only the YubiKey creates and which works once.

### Two methods wherever a quantum computer matters
X25519 with ML-KEM-1024, Ed25519 with ML-DSA-65. Every secret has 256 random bits, so there is no password hashing.
Argon2 exists only to read KeePass files.

### Devices keep signed logs
Each device writes its own encrypted, chained and signed log per database. Merging takes the newest version per field and
shows real conflicts. Logs travel as they are, so syncing works while locked.

### The hub is any device that is on
There is no central device. Every device passes on what it has, so two phones can meet through a computer.

### A removed device deletes its own copy
The person signs a farewell that names the device and the lock made at the removal. All own devices pass it on while locked.
Only a device that is still linked to the sender and has no newer lock obeys, so neither a friend nor an old farewell can erase one.

### GitHub cannot ship an update
Workflows build drafts. The app accepts only releases with a YubiKey signature and a post-quantum signature made by the
developer.

## Commands
- `bash tools/check.sh` – build and test everything except Android
- `bash tools/build.sh <project>` – build one project and show only findings
