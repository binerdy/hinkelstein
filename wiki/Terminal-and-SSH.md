# Terminal and SSH

**TL;DR** `hink` asks the running app, you see what is wanted and touch your YubiKey. No secrets in files, scripts or your shell history.

A secret is called `database/title` or `database/title/field`.

**API keys** have their own kind of entry, with account and address. `dev/api` gives the key, `dev/api/website` the address and `dev/api/username` the account.

## Best first

**1. Do not take the secret out at all.** Your API wants a signed token? Let Hinkelstein sign it:

```powershell
curl.exe https://api.example.com/orders --oauth2-bearer "$(hink jwt --key dev/signer --aud my-api)"
```

The private key stays in the vault. The token expires after five minutes. On the entry, turn on **Use only, never show**, and nobody gets the key out by accident, not even you.

**2. Hand the program a file that exists only in memory.** It can be read once:

```powershell
hink run --file key=dev/signer -- myapp --key "{key}"
```

**3. Put it into a variable or a pipe:**

```powershell
$password = hink get dev/database
```

**4. Environment variable, if there is no other way.** Other programs of the same user can read it:

```powershell
hink run --env API_KEY=dev/api -- myapp
```

`hink help` lists everything.

## PowerShell SecretManagement

Unpack `Hinkelstein-powershell.zip` into a folder of `$env:PSModulePath`, then:

```powershell
Register-SecretVault -Name Hinkelstein -ModuleName Hinkelstein
```

```powershell
Get-Secret dev/api -Vault Hinkelstein
```

## SSH and Git

Create an entry of the kind **Key pair**, choose **Copy public key for SSH** and add it to your server or to GitHub. Then tell SSH where to ask, in `~/.ssh/config`:

```
Host *
  IdentityAgent //./pipe/hinkelstein-ssh-agent
```

On Linux it is `/tmp/CoreFxPipe_hinkelstein-ssh-agent`.

Git for Windows brings its own SSH, which cannot do this. Use the one from Windows:

```powershell
git config --global core.sshCommand C:/Windows/System32/OpenSSH/ssh.exe
```

**One touch, one signature.** After the touch Hinkelstein shows what it is about: *Sign in as “root” with the key “server”?* If that is not what you just started, refuse. It signs only what SSH and Git need, nothing else.

Other programs, such as Android's `apksigner`, [can have things signed too](Signing-for-programs).

## Good to know

- The question shows two things: what the program **really** gets, and below it what the program **says** it is for. Trust the first.
- `hink run` looks for programs only where they are installed. For one in the current folder write `./myapp`.
- One request gets at most ten secrets.
- `hink run --file` does not work with very old Windows programs, such as Windows PowerShell 5.1 itself. They refuse to open this kind of file. PowerShell 7, .NET and OpenSSL are fine.
- `hink get` does not print on the screen unless you add `--show`.
- You can turn all of this off in the settings.
