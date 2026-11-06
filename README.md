# Claude Switch

A small macOS menu bar app that switches **Claude Code** between your normal Claude account and a **Kiro API key** — with one click.

- **ON** → every new `claude` session, in any terminal, any repo, or VS Code, runs through Kiro.
- **OFF** → `claude` is back to your normal Claude account.

No `export` commands, no editing shell files.

---

## Contents

1. [Requirements](#requirements)
2. [Install the app](#1-install-the-app)
3. [First-time setup](#2-first-time-setup)
4. [Daily use](#3-daily-use)
5. [How it works](#how-it-works)
6. [Troubleshooting](#troubleshooting)
7. [Uninstall](#uninstall)
8. [For developers: building from source](#for-developers-building-from-source)

---

## Requirements

| What | Notes |
|---|---|
| macOS 13 (Ventura) or newer | Apple Silicon or Intel |
| A Kiro API key | Starts with `ksk_…`. Each person uses their **own** key. |
| Homebrew | Used to install kirocc. The app helps you install it if missing. |
| Internet connection | For the one-time installs and for Claude itself. |

You do **not** need to install anything else by hand — the app's setup screen installs kirocc and Claude Code for you.

---

## 1. Install the app

1. Get `Claude-Switch.zip` (AirDrop, Slack, Drive, email…).
2. Double-click the zip to unzip it.
3. Drag **`Claude Switch.app`** into your **Applications** folder.
4. Open it the first time with **right-click → Open → Open**.

   macOS warns you because the app is not from the App Store. If you don't see an **Open** button:

   - Try opening it once, then go to **System Settings → Privacy & Security**, scroll down and click **Open Anyway**.
   - If macOS says the app is **"damaged"**, run this once in Terminal, then open it again:

     ```bash
     xattr -dr com.apple.quarantine "/Applications/Claude Switch.app"
     ```

5. A **⇄** (two arrows) icon appears in the **top menu bar**. That's the app — it has no Dock icon and no window.

---

## 2. First-time setup

Click the **⇄** icon. You'll see a checklist with three steps:

### Step 1 — Install kirocc (the Kiro proxy)

- Click **Install**. It runs `brew install --cask d-kuro/tap/kirocc` in the background (about a minute).
- If you see **Get Homebrew** instead, Homebrew isn't installed yet:
  1. Click **Get Homebrew** — a Terminal window opens.
  2. Follow the prompts (it asks for your Mac password).
  3. When it says *Done*, come back to the menu and click **Check again**, then **Install**.

### Step 2 — Install Claude Code

- Click **Install** (skip if you already have Claude Code — it will already show a ✓).
- It runs the official installer: `curl -fsSL https://claude.ai/install.sh | bash`.

### Step 3 — Add your Kiro API key

- Paste your key (`ksk_…`) into the box and click **Save**.
- The key is saved in your **macOS Keychain**, not in any file. It never leaves your Mac and is never inside the app or the zip.

When all three show ✓, the menu switches to the main screen.

---

## 3. Daily use

Click **⇄** in the menu bar:

| Control | What it does |
|---|---|
| **Use Kiro API** (switch) | **ON:** starts the Kiro proxy and points Claude Code at it. **OFF:** stops the proxy and restores normal Claude. |
| **Open Claude in a Folder…** | Pick a project folder; opens Terminal there and runs `claude`. |
| **Launch at login** | Starts Claude Switch automatically when you log in (move the app to Applications first). |
| **Change API Key** | Replace your saved Kiro key. If Kiro is ON, the proxy restarts with the new key. |
| **Logs** | Opens the log folder (`~/Library/Logs/ClaudeSwitch/`). |
| **Quit** | Quits the app **and switches Claude Code back to normal**. |

The status line under the title shows:

- 🟢 **Using Kiro API** — ON and the proxy is running
- ⚪ **Normal Claude Code** — OFF

The menu bar icon is filled in (**⇄** solid) while Kiro is ON.

### Typical flow

1. Click **⇄** → turn **Use Kiro API** ON.
2. Open any terminal, `cd` into any repo, run `claude`. It uses Kiro.
3. Done for the day? Turn it OFF (or just Quit).

> **Important:** a Claude session that is **already open** keeps the setting it started with. After switching ON or OFF, close and reopen your `claude` sessions.

### Checking it's really using Kiro

Inside Claude Code, run `/status`. With Kiro ON you should see the base URL `http://127.0.0.1:3456`.

---

## How it works

```
 claude  ──►  http://127.0.0.1:3456  (kirocc, running locally)  ──►  Kiro API
              ▲
              └── set via ~/.claude/settings.json "env" while the switch is ON
```

**kirocc** is a small local proxy server ([github.com/d-kuro/kirocc](https://github.com/d-kuro/kirocc)) that accepts Claude Code's requests and forwards them to Kiro using your Kiro key.

When you turn the switch **ON**, the app:

1. Reads your Kiro key from the Keychain.
2. Starts `kirocc` on port **3456** with `KIRO_API_KEY` set (only the proxy ever sees the real key).
3. Adds two entries to the `env` section of `~/.claude/settings.json`:

   ```json
   "env": {
     "ANTHROPIC_BASE_URL": "http://127.0.0.1:3456",
     "ANTHROPIC_AUTH_TOKEN": "dummy"
   }
   ```

   Claude Code reads this file every time it starts, which is why it works in **every** terminal and repo without changing your shell.

When you turn it **OFF** (or Quit), the app removes exactly those two entries and stops kirocc. Your other Claude Code settings are never touched.

Extra safety:

- Before its first change, the app saves a copy of your settings as `~/.claude/settings.json.before-claudeswitch`.
- If kirocc crashes while the switch is ON, the app restarts it automatically within a few seconds.
- If port 3456 is already used by a different program, the app tells you instead of overriding it.
- If kirocc is already running (e.g. you started it by hand), the app reuses it.

### Files the app uses

| Path | Purpose |
|---|---|
| Keychain item `ClaudeSwitch` / `kiro-api-key` | Your Kiro API key |
| `~/.claude/settings.json` | Claude Code settings (only the two `env` entries above) |
| `~/.claude/settings.json.before-claudeswitch` | One-time backup of your settings |
| `~/Library/Logs/ClaudeSwitch/` | kirocc and install logs |
| `~/Library/Application Support/ClaudeSwitch/` | Small helper scripts for opening Terminal |

---

## Troubleshooting

| Problem | Fix |
|---|---|
| "Cannot be opened because the developer cannot be verified" | Right-click → Open, or System Settings → Privacy & Security → **Open Anyway**. |
| "App is damaged" | Run `xattr -dr com.apple.quarantine "/Applications/Claude Switch.app"` |
| Don't see the ⇄ icon | The menu bar may be full — quit some menu bar apps, or check with `pgrep -fl "Claude Switch"`. |
| `claude` still uses my normal account | Close and reopen the Claude session. Check the switch is ON (icon filled). Run `/status` in Claude. |
| "Port 3456 is used by another app" | Quit the program using it, or find it with `lsof -nP -iTCP:3456 -sTCP:LISTEN`. |
| Errors / no reply from Claude with Kiro ON | Open **Logs** → `kirocc.log`. Often a wrong or expired key: use **Change API Key**. |
| Install button failed | Check `install-kirocc.log` / `install-claude.log` in **Logs**. |
| Launch at login didn't work | Move the app to `/Applications` first, then tick it again. |
| Want to go back to normal right now | Turn the switch OFF, or Quit the app. |

Run kirocc by hand (for debugging):

```bash
KIRO_API_KEY=ksk_... kirocc -port 3456
```

---

## Uninstall

1. Click **⇄** → **Quit** (this restores normal Claude Code settings).
2. Delete `/Applications/Claude Switch.app`.
3. Optional clean-up:

   ```bash
   security delete-generic-password -s ClaudeSwitch -a kiro-api-key   # remove saved key
   rm -rf ~/Library/Logs/ClaudeSwitch ~/Library/"Application Support"/ClaudeSwitch
   brew uninstall --cask kirocc                                        # remove the proxy
   ```

---

## For developers: building from source

### Project layout

```
ClaudeSwitch/
├── README.md              this file
├── build.sh               builds the .app and the shareable .zip
├── .gitignore             ignores build outputs (.app, .zip, build/)
└── src/
    ├── ClaudeSwitch.swift the whole app (SwiftUI menu bar app)
    ├── Info.plist         app name, bundle id, version, "menu bar only"
    └── icon.swift         draws the app icon
```

`Claude Switch.app` and `Claude-Switch.zip` are **generated** by `build.sh` — don't edit them directly.

### Build

Needs the Xcode Command Line Tools (`xcode-select --install`). Full Xcode is not required.

```bash
cd ClaudeSwitch
./build.sh
```

This produces:

- `Claude Switch.app` — universal binary (Apple Silicon + Intel), ad-hoc signed
- `Claude-Switch.zip` — the app + this README, ready to share

### Install your build locally

```bash
osascript -e 'quit app "Claude Switch"'
rm -rf "/Applications/Claude Switch.app"
cp -R "Claude Switch.app" /Applications/
open "/Applications/Claude Switch.app"
```

### Releasing a new version

1. Bump `CFBundleVersion` / `CFBundleShortVersionString` in `src/Info.plist`.
2. Run `./build.sh`.
3. Share the new `Claude-Switch.zip`. Users replace the old app in Applications; their saved key and settings are kept.

### Code overview (`src/ClaudeSwitch.swift`)

| Section | Responsibility |
|---|---|
| `Keychain` | Save / read the Kiro key via the `security` CLI |
| `ClaudeSettings` | Add / remove the two `env` entries in `~/.claude/settings.json` |
| `Server` | Start / stop `kirocc` on port 3456 |
| `AppModel` | App state, ON/OFF logic, installers, watchdog, launch at login |
| `MenuView` | The menu bar UI (setup checklist and main screen) |
| `AppDelegate` | Switches Claude back to normal when the app quits |
