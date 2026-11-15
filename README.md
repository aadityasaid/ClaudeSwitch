<div align="center">

<img src="assets/readme/hero.svg" alt="Claude Switch — one click to run Claude Code on your Kiro API key" width="100%">

<br>

[![macOS](https://img.shields.io/badge/macOS-13%2B-111111?logo=apple&logoColor=white)](macos/README.md)
[![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?logo=windows&logoColor=white)](windows/README.md)
[![Architectures](https://img.shields.io/badge/arch-x64%20%7C%20ARM64-7338bf)](#download)
[![No admin](https://img.shields.io/badge/admin-not%20required-2ea44f)](#faq)
[![Release](https://img.shields.io/github/v/release/aadityasaid/ClaudeSwitch?color=d97857&label=release)](https://github.com/aadityasaid/ClaudeSwitch/releases/latest)

**Flip one switch and every new `claude` session — in any terminal, any repo, or VS Code — runs on your Kiro API key.**<br>
Flip it back and you're on your normal Claude account. No `export` commands, no shell edits.

[**Download**](#download) · [How it works](#how-it-works) · [FAQ](#faq) · [Build from source](#building-from-source)

</div>

---

## Download

<table>
<tr>
<td width="50%" align="center" valign="top">

### macOS

<img src="assets/readme/macos.svg" alt="Claude Switch in the macOS menu bar" width="100%">

**Menu bar app** · macOS 13+ · Apple Silicon & Intel

[**⬇ Download `Claude-Switch-macOS.zip`**](https://github.com/aadityasaid/ClaudeSwitch/releases/latest)

[macOS guide →](macos/README.md)

</td>
<td width="50%" align="center" valign="top">

### Windows

<img src="assets/readme/windows.svg" alt="Claude Switch in the Windows 11 tray" width="100%">

**Tray app** · Windows 10 / 11 · x64 & ARM64

[**⬇ Download `ClaudeSwitchSetup.exe`**](https://github.com/aadityasaid/ClaudeSwitch/releases/latest)

[Windows guide →](windows/README.md)

</td>
</tr>
</table>

> [!NOTE]
> Each person needs their **own** Kiro API key (`ksk_…`). It's stored encrypted on that computer — macOS Keychain or Windows DPAPI — and is never part of the app or the download.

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
3. Click **⇄** in the menu bar, follow the setup
   (installs kirocc + Claude Code if needed), paste your key.
4. Turn on **Use Kiro API**.

</td>
<td valign="top">

1. Run **ClaudeSwitchSetup.exe**
   (*More info → Run anyway* if SmartScreen asks).
2. Click **Install → Finish**.
3. Click the **⇄** tray icon, install Claude Code if needed, paste your key.
4. Turn on the **Kiro API** switch.

</td>
</tr>
</table>

Then open a **new** terminal anywhere and run `claude` — that's it.

<img src="assets/readme/terminal.svg" alt="Running claude, then /status shows the base URL http://127.0.0.1:3456" width="100%">

Run `/status` inside Claude Code to check: with Kiro ON the base URL is `http://127.0.0.1:3456`.

---

## Features

<table>
<tr>
<td width="33%" valign="top">

**One switch**<br>
<sub>Kiro ON / OFF from the menu bar or system tray. Quitting the app always switches back to normal.</sub>

</td>
<td width="33%" valign="top">

**Works everywhere**<br>
<sub>Any terminal, any repo, VS Code — Claude Code picks it up from its own settings file.</sub>

</td>
<td width="33%" valign="top">

**Guided setup**<br>
<sub>First launch installs the kirocc proxy (bundled on Windows) and Claude Code for you.</sub>

</td>
</tr>
<tr>
<td valign="top">

**Key stays safe**<br>
<sub>Stored in the macOS Keychain / Windows DPAPI. Only the local proxy ever sees it.</sub>

</td>
<td valign="top">

**Self-healing**<br>
<sub>If the proxy stops while ON, it's restarted automatically. State is restored after a reboot.</sub>

</td>
<td valign="top">

**Careful with your settings**<br>
<sub>Only two entries are added and removed; everything else is untouched, with a one-time backup.</sub>

</td>
</tr>
</table>

---

## How it works

<img src="assets/readme/how-it-works.svg" alt="claude sends requests to kirocc on 127.0.0.1:3456, which forwards them to the Kiro API" width="100%">

[kirocc](https://github.com/d-kuro/kirocc) is a small local proxy that accepts Claude Code's requests and forwards them to Kiro using your Kiro key.

When you switch **ON**, the app:

1. Reads your Kiro key from secure storage.
2. Starts `kirocc` on port **3456** with `KIRO_API_KEY` set — only the proxy sees the real key.
3. Adds two entries to the `env` section of Claude Code's user settings
   (`~/.claude/settings.json` on macOS, `%USERPROFILE%\.claude\settings.json` on Windows):

   ```json
   "env": {
     "ANTHROPIC_BASE_URL": "http://127.0.0.1:3456",
     "ANTHROPIC_AUTH_TOKEN": "dummy"
   }
   ```

Claude Code reads that file every time it starts, so it works in every terminal and repo.

When you switch **OFF** (or quit), it removes exactly those two entries and stops kirocc. A one-time backup of your settings is saved as `settings.json.before-claudeswitch`.

|  | macOS | Windows |
|---|---|---|
| App | SwiftUI menu bar app | C# WinForms tray app (.NET Framework 4.8, built into Windows) |
| kirocc | Installed via Homebrew from the setup screen | Bundled (x64 + ARM64), cross-compiled from source |
| Key storage | Keychain | DPAPI-encrypted file (current user only) |
| Start at login | *Launch at login* | *Start with Windows* |
| Installs to | `/Applications` | `%LOCALAPPDATA%\ClaudeSwitch` (no admin) |
| Uninstall | Quit, delete the app | Settings → Apps → Claude Switch |

---

## FAQ

<details>
<summary><b>I switched ON but <code>claude</code> still uses my normal account</b></summary>

A Claude session that is already open keeps the setting it started with. Close it and run `claude` again in a new terminal. Check with `/status`.
</details>

<details>
<summary><b>macOS says the app "can't be opened" / Windows shows "Windows protected your PC"</b></summary>

The apps aren't signed with a paid developer certificate.
**macOS:** right-click the app → **Open** → **Open** (or System Settings → Privacy & Security → **Open Anyway**).
**Windows:** click **More info → Run anyway**.
</details>

<details>
<summary><b>Where is my Kiro key stored? Is it shared?</b></summary>

Only on your computer: the macOS Keychain, or `%LOCALAPPDATA%\ClaudeSwitch\key.dat` encrypted with Windows DPAPI for your user. It is passed only to the local kirocc process.
</details>

<details>
<summary><b>Do I need admin rights?</b></summary>

No. On Windows everything installs per user. On macOS only Homebrew (if you don't have it yet) asks for your password.
</details>

<details>
<summary><b>"Port 3456 is used by another app"</b></summary>

Another program is listening on port 3456. Close it and turn the switch on again. If you already run kirocc yourself on that port, Claude Switch simply reuses it.
</details>

<details>
<summary><b>How do I uninstall?</b></summary>

**macOS:** menu bar → **Quit** (restores normal Claude), then delete the app.
**Windows:** Settings → Apps → **Claude Switch** → Uninstall.
Claude Code itself is not removed. Details in the [macOS](macos/README.md#uninstall) and [Windows](windows/README.md#uninstall) guides.
</details>

---

## Building from source

Everything builds on a Mac.

```bash
brew install go dotnet makensis   # Windows build only (Xcode Command Line Tools needed for both)

./build.sh            # both platforms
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
├── build.sh                  ./build.sh [mac|windows|all] → dist/
├── assets/
│   ├── icon.swift            draws the app icon (.icns and .ico)
│   └── readme/               animated SVGs used on this page
├── macos/
│   ├── README.md             macOS guide
│   ├── ClaudeSwitch.swift    the menu bar app (SwiftUI)
│   └── Info.plist            name, bundle id, version
└── windows/
    ├── README.md             Windows guide
    ├── ClaudeSwitch.csproj   the tray app (C# WinForms, .NET Framework 4.8)
    ├── app.manifest          no admin prompt, DPI aware
    ├── src/                  app source + src/UI (Windows 11-style controls)
    └── installer/
        └── ClaudeSwitch.nsi  NSIS installer → ClaudeSwitchSetup.exe
```

`build/`, `dist/`, `bin/` and `obj/` are generated and git-ignored.

### Releasing a new version

1. Bump the version — macOS in `macos/Info.plist` (`CFBundleShortVersionString` / `CFBundleVersion`), Windows in `windows/ClaudeSwitch.csproj` (`<Version>`).
2. Run `./build.sh`.
3. Publish both files as a GitHub Release (the Download buttons above point to the latest release):

   ```bash
   gh release create v2.1.0 dist/Claude-Switch-macOS.zip dist/ClaudeSwitchSetup.exe \
     --title "Claude Switch 2.1.0" --notes "macOS menu bar app and Windows tray app."
   ```

Users install over the old version; their saved key and settings are kept.

---

<div align="center">
<sub>
Built on <a href="https://github.com/d-kuro/kirocc">kirocc</a> (Apache-2.0) by d-kuro · Not affiliated with Anthropic or Kiro.
</sub>
</div>
