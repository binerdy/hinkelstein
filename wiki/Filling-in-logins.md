# Filling in logins

**TL;DR** Hinkelstein offers a login, you touch your YubiKey, exactly this one login is filled in. The vault stays locked.

## Android

Turn it on once: **Settings → Fill in other apps → Turn on in the phone settings**, then choose Hinkelstein.

From then on, *Fill with Hinkelstein* appears at every login field, in apps and in browsers. After you sign up somewhere, Android offers to save the new login.

Hinkelstein knows which app or website is asking and offers only what belongs there. For an app it sees the first time, you choose the login yourself and it remembers.

It recognises apps and browsers **by their signature**, not by their name. A fake app that calls itself like your bank gets nothing by itself, and you get a warning. Known browsers are Chrome, Firefox, Edge, Brave, Samsung Internet, Opera, Vivaldi, DuckDuckGo and Chromium. In any other browser use copy and paste.

Before you touch the YubiKey, the screen says who is asking: *Login for shop.example*. Have a short look.

## Browser on your computer

1. Download `Hinkelstein-browser.zip` from the [releases](https://github.com/binerdy/hinkelstein/releases) and unpack it.
2. In Chrome, Edge or Brave open `chrome://extensions`, turn on *Developer mode*, choose *Load unpacked* and the folder.
3. Once, in a terminal: `hink browser install`

Now press **Ctrl+Shift+H** on a login page, or click the icon.

**Why this is the safest way:** the extension checks the address. On a fake page such as `paypa1.com` you get nothing, even if you do not notice the trick yourself.

What the icon tells you: `?` no login for this page, `off` Hinkelstein is not running, `!` something went wrong.

## Other programs on Windows

1. Click into the user name field.
2. Press **Ctrl+Alt+H**.
3. Choose the login and touch your YubiKey. Hinkelstein types user name, Tab, password.

> Not for websites. Typing cannot check the address.

## Copy and paste

Always works. The password disappears from the clipboard after 30 seconds. Windows keeps it out of the clipboard history, Android out of the preview.
