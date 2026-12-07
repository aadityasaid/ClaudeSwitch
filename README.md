<div align="center">

<img src="assets/readme/hero.svg" alt="Claude Switch — switch Claude Code between Claude accounts and your Kiro API key" width="100%">

<br>

[![Version](https://img.shields.io/badge/version-2.0-7338bf)](#whats-new-in-v20)
[![macOS](https://img.shields.io/badge/macOS-13%2B-111111?logo=apple&logoColor=white)](macos/README.md)
[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white)](windows/README.md)
[![Architectures](https://img.shields.io/badge/arch-x64%20%7C%20ARM64-d97857)](#download)
[![No admin](https://img.shields.io/badge/admin-not%20required-2ea44f)](#faq)

**One menu for Claude Code: switch between your Claude accounts, see each account's usage, or flip every new `claude` session onto your Kiro API key.**<br>
Works in any terminal, any repo, and VS Code. No `export` commands, no shell edits, no logging in again.

[**Download**](#download) · [What's new](#whats-new-in-v20) · [How it works](#how-it-works) · [FAQ](#faq) · [Build from source](#building-from-source)

</div>

---

## What's new in v2.0

<img src="assets/readme/accounts.svg" alt="Accounts: switch between Claude accounts and see each account's session and weekly usage" width="100%">

| | |
|---|---|
| **Multiple Claude accounts** | Add your work and personal Claude logins, give each a name, and switch with one click. You sign in **once per account** — no more `/login` every time. |
| **Usage at a glance** | Every account card shows its **session** and **weekly** limits as live bars, with the time each one resets. |
| **Rename & manage** | Rename an account anytime, log in again, or remove it — from the `⋯` menu on its card. |
| **Same app on Windows** | The Windows tray app gets the full feature set, in a Windows 11-style panel that follows light/dark mode. |
| **Kiro still one click** | The Kiro API switch works exactly as before and takes priority while it's on. |

---

## Download

<table>
<tr>
<td width="50%" align="center" valign="top">

### macOS

<img src="assets/readme/macos.svg" alt="Claude Switch in the macOS menu bar" width="100%">

**Menu bar app** · macOS 13+ · Apple Silicon & Intel

[**⬇ Download `Claude-Switch-macOS.zip`**](https://github.com/aadityasaid/ClaudeSwitch/raw/main/v2.0/Claude-Switch-macOS.zip)

[macOS guide →](macos/README.md)

</td>
<td width="50%" align="center" valign="top">

### Windows

<img src="assets/readme/windows.svg" alt="Claude Switch in the Windows 11 tray" width="100%">

**Tray app** · Windows 10 / 11 · x64 & ARM64

[**⬇ Download `ClaudeSwitchSetup.exe`**](https://github.com/aadityasaid/ClaudeSwitch/raw/main/v2.0/ClaudeSwitchSetup.exe)

[Windows guide →](windows/README.md)

</td>
</tr>
</table>

Both downloads live in the [`v2.0/`](v2.0) folder of this repo.

> [!NOTE]
> Kiro mode needs your **own** Kiro API key (`ksk_…`). It's stored encrypted on your computer — macOS Keychain or Windows DPAPI — and is never part of the app or the download. Claude account logins are kept by Claude Code itself; Claude Switch never reads or copies them.

---

## Quick start

<table>
<tr>
<th width="50%">🍎 macOS</th>
<th width="50%">🪟 Windows</th>
</tr>
<tr>
<td valign="top">

1. Unzip and drag **Claude Switch** into **Applications**.
2. Open it once with **right-click → Open**.
3. Click **⇄** in the menu bar and follow the short setup.

</td>
<td valign="top">

1. Run **ClaudeSwitchSetup.exe**
   (*More info → Run anyway* if SmartScreen asks).
2. Click **Install → Finish**.
3. Click the **⇄** tray icon and follow the short setup.

</td>
</tr>
<tr>
<td colspan="2">

**Add an account:** under **Accounts** click **＋**, type a name (e.g. *Personal*) and choose **Add & Log in** — Claude's own sign-in opens; log in with that account. Repeat for each account.

**Switch:** click an account card (or **Use**). Every new `claude` session now uses it.

**Kiro:** turn on **Use Kiro API** to send new sessions through your Kiro key instead.

</td>
</tr>
</table>

Then open a **new** terminal anywhere and run `claude`.

<img src="assets/readme/terminal.svg" alt="Running claude, then /status shows the base URL http://127.0.0.1:3456" width="100%">

Run `/status` inside Claude Code to see which account — or Kiro (`http://127.0.0.1:3456`) — the session is using.

---

## Features

<table>
<tr>
<td width="33%" valign="top">

**Multiple accounts**<br>
<sub>Named Claude logins, switched with one click. Log in once per account; Claude Code keeps each login.</sub>

</td>
<td width="33%" valign="top">

**Usage bars**<br>
<sub>Session and weekly limits per account, with reset times — straight from Claude Code's own <code>/usage</code>.</sub>

</td>
<td width="33%" valign="top">

**Kiro in one switch**<br>
<sub>Route every new session through your Kiro API key; quitting the app always switches back.</sub>

</td>
</tr>
<tr>
<td valign="top">

**Works everywhere**<br>
<sub>Any terminal, any repo, VS Code — Claude Code picks it up from its own settings file.</sub>

</td>
<td valign="top">

**Shared setup**<br>
<sub>Settings, skills, plugins, statusline and history are shared by every account.</sub>

</td>
<td valign="top">

**Safe & self-healing**<br>
<sub>Keys in Keychain / DPAPI, settings backed up, the Kiro proxy restarts itself if it stops.</sub>

</td>
</tr>
</table>

---

## How it works

<img src="assets/readme/how-it-works.svg" alt="claude sends requests to kirocc on 127.0.0.1:3456, which forwards them to the Kiro API" width="100%">

Claude Switch only edits the `env` section of Claude Code's user settings
(`~/.claude/settings.json` on macOS, `%USERPROFILE%\.claude\settings.json` on Windows). Claude Code reads that file every time it starts, so every terminal and repo follows the switch.

**Accounts.** Each extra account gets its own Claude Code config folder in `~/.claude-profiles/`. This is the method Anthropic documents for multiple accounts (`CLAUDE_CONFIG_DIR`): every folder holds its own `/login`, done once through Claude Code's own sign-in. Switching sets:

```json
"env": { "CLAUDE_CONFIG_DIR": "~/.claude-profiles/personal-3f9a1c" }
```

Your settings, skills, plugins, statusline and history are linked into each profile so nothing else changes. The **Default** account is your normal `~/.claude` login. Usage bars come from running Claude Code's own `/usage` for each account in the background — it uses no tokens.

**Kiro.** Turning Kiro on starts [kirocc](https://github.com/d-kuro/kirocc), a small local proxy, on port **3456** with your Kiro key, and adds:

```json
"env": {
  "ANTHROPIC_BASE_URL": "http://127.0.0.1:3456",
  "ANTHROPIC_AUTH_TOKEN": "dummy"
}
```

Kiro takes priority over the selected account while it's on. Turning it off (or quitting) removes exactly those two entries and stops kirocc. A one-time backup of your settings is saved as `settings.json.before-claudeswitch`.

|  | macOS | Windows |
|---|---|---|
| App | SwiftUI menu bar app | C# WinForms tray app (.NET Framework 4.8, built into Windows) |
| Account folders | `~/.claude-profiles/` (symlinks to shared items) | `%USERPROFILE%\.claude-profiles\` (junctions to shared folders) |
| kirocc | Installed via Homebrew from the setup screen | Bundled (x64 + ARM64), cross-compiled from source |
| Kiro key storage | Keychain | DPAPI-encrypted file (current user only) |
| Installs to | `/Applications` | `%LOCALAPPDATA%\ClaudeSwitch` (no admin) |
| Uninstall | Quit, delete the app | Settings → Apps → Claude Switch |

---

## FAQ

<details>
<summary><b>I switched, but <code>claude</code> still uses the old account (or Kiro)</b></summary>

A Claude session that is already open keeps the account it started with. Close it and run `claude` again in a new terminal. If Kiro is ON, it overrides the selected account — turn it off to use the account. Check with `/status`.
</details>

<details>
<summary><b>Does Claude Switch store my Claude login?</b></summary>

No. Each account's login is created and kept by Claude Code itself (in its own config folder), using Claude's normal sign-in page. Claude Switch only reads the account's email to show it on the card. Removing an account signs it out through Claude Code and deletes its folder — your shared settings and history are untouched.
</details>

<details>
<summary><b>Where does the usage come from? Does checking it cost tokens?</b></summary>

From Claude Code's own `/usage` screen, run in the background for each signed-in account. It doesn't use any tokens. Press ↻ to refresh; it also refreshes when you open the menu if the last check is more than two minutes old.
</details>

<details>
<summary><b>Can I share accounts or use extra accounts to get around limits?</b></summary>

Claude subscriptions are for the account owner's own use, and Anthropic's usage limits assume ordinary individual usage. Switching between **your own** accounts (for example work and personal) is the intended use. See Anthropic's [Consumer Terms](https://www.anthropic.com/legal/consumer-terms) and [Usage Policy](https://www.anthropic.com/legal/aup).
</details>

<details>
<summary><b>macOS says the app "can't be opened" / Windows shows "Windows protected your PC"</b></summary>

The apps aren't signed with a paid developer certificate.
**macOS:** right-click the app → **Open** → **Open** (or System Settings → Privacy & Security → **Open Anyway**).
**Windows:** click **More info → Run anyway**.
</details>

<details>
<summary><b>Do I need admin rights?</b></summary>

No. On Windows everything installs per user. On macOS only Homebrew (if you don't have it yet) asks for your password.
</details>

<details>
<summary><b>"Port 3456 is used by another app"</b></summary>

Another program is listening on port 3456. Close it and turn Kiro on again. If you already run kirocc yourself on that port, Claude Switch simply reuses it.
</details>

<details>
<summary><b>How do I uninstall?</b></summary>

**macOS:** menu bar → **Quit** (restores normal Claude), then delete the app.
**Windows:** Settings → Apps → **Claude Switch** → Uninstall.
Claude Code itself is not removed. Extra account folders live in `~/.claude-profiles/` — remove accounts from the app first to sign them out. Details in the [macOS](macos/README.md#uninstall) and [Windows](windows/README.md#uninstall) guides.
</details>

---

## Building from source

Everything builds on a Mac.

```bash
brew install go dotnet makensis   # Windows build only (Xcode Command Line Tools needed for both)

./build.sh            # both platforms → dist/ and v<version>/
./build.sh mac        # dist/Claude Switch.app + dist/Claude-Switch-macOS.zip
./build.sh windows    # dist/ClaudeSwitchSetup.exe
```

| Needs | For |
|---|---|
| Xcode Command Line Tools (`xcode-select --install`) | icon, macOS app |
| Go | Windows — kirocc has no official Windows release, so it's cross-compiled (version set by `KIROCC_VERSION` in `build.sh`) |
| .NET SDK | Windows — compiles `ClaudeSwitch.exe` |
| NSIS (`makensis`) | Windows — packages `ClaudeSwitchSetup.exe` |

### Repository layout

```
ClaudeSwitch/
├── README.md                 this page
├── build.sh                  ./build.sh [mac|windows|all] → dist/ + v<version>/
├── v2.0/                     release builds: Claude-Switch-macOS.zip, ClaudeSwitchSetup.exe
├── assets/
│   ├── icon.swift            draws the app icon (.icns and .ico)
│   └── readme/               animated SVGs used on this page
├── macos/
│   ├── README.md             macOS guide
│   ├── ClaudeSwitch.swift    the menu bar app (SwiftUI): Kiro, accounts, usage
│   └── Info.plist            name, bundle id, version
└── windows/
    ├── README.md             Windows guide
    ├── ClaudeSwitch.csproj   the tray app (C# WinForms, .NET Framework 4.8)
    ├── app.manifest          no admin prompt, DPI aware
    ├── src/                  app source — Profiles.cs (accounts + usage), TrayApp.cs, PanelForm.cs …
    │   └── UI/               Windows 11-style controls (AccountCard, ToggleSwitch, …)
    └── installer/
        └── ClaudeSwitch.nsi  NSIS installer → ClaudeSwitchSetup.exe
```

`build/`, `dist/`, `bin/` and `obj/` are generated and git-ignored.

### Releasing a new version

1. Bump the version — macOS in `macos/Info.plist` (`CFBundleShortVersionString` / `CFBundleVersion`), Windows in `windows/ClaudeSwitch.csproj` (`<Version>`) and `windows/app.manifest`.
2. Run `./build.sh` — both builds are copied into a `v<version>/` folder.
3. Commit that folder, and optionally publish the same files as a GitHub Release:

   ```bash
   gh release create v2.0 v2.0/Claude-Switch-macOS.zip v2.0/ClaudeSwitchSetup.exe \
     --title "Claude Switch 2.0" --notes "Multiple Claude accounts with usage bars, on macOS and Windows."
   ```

Users install over the old version; their saved key, accounts and settings are kept.

---

<div align="center">
<sub>
Built on <a href="https://github.com/d-kuro/kirocc">kirocc</a> (Apache-2.0) by d-kuro · Not affiliated with Anthropic or Kiro.
</sub>
</div>
