# Claude Switch for Windows

A small Windows **system tray** app that switches **Claude Code** between your normal Claude account and a **Kiro API key** — with one click.

- **ON** → every new `claude` session, in any terminal, any repo, or VS Code, runs through Kiro.
- **OFF** → `claude` is back to your normal Claude account.

---

## Contents

1. [Requirements](#requirements)
2. [Install](#1-install)
3. [First-time setup](#2-first-time-setup)
4. [Daily use](#3-daily-use)
5. [How it works](#how-it-works)
6. [Troubleshooting](#troubleshooting)
7. [Uninstall](#uninstall)
8. [For developers](#for-developers)

---

## Requirements

| What | Notes |
|---|---|
| Windows 10 or 11 | x64 or ARM64 |
| A Kiro API key | Starts with `ksk_…`. Each person uses their **own** key. |
| Internet connection | For installing Claude Code and for Claude itself. |

Nothing else to install by hand: **kirocc (the Kiro proxy) is included**, the app runs on the .NET Framework that's already part of Windows, and it can install Claude Code for you. **No admin rights are needed.**

---

## 1. Install

1. Copy **`ClaudeSwitchSetup.exe`** to the PC (email, Drive, USB, Teams…).
2. Double-click it.
   - If a blue **"Windows protected your PC"** box appears: click **More info → Run anyway**.
     *(It appears because the installer isn't signed with a paid certificate.)*
3. Click **Install**, then **Finish** (leave *Start Claude Switch now* ticked).

The installer:

- Installs to `%LOCALAPPDATA%\ClaudeSwitch` (your user only).
- Picks the right `kirocc.exe` for your PC (x64 or ARM64).
- Adds **Claude Switch** to the **Start Menu** and the **Desktop**.
- Adds an entry in **Settings → Apps** so you can uninstall it normally.

To update later, just run a newer `ClaudeSwitchSetup.exe` — your key and settings are kept.

### Finding the icon

The app lives in the **system tray** (bottom-right, next to the clock). Windows often hides new icons:

- Click the **^** arrow next to the clock — look for a round **⇄** icon.
- To keep it always visible: drag it from the ^ popup onto the taskbar, or go to
  **Settings → Personalization → Taskbar → Other system tray icons** and turn **Claude Switch** on.

Opening **Claude Switch** from the Start Menu or Desktop while it's already running simply shows its panel.

---

## 2. First-time setup

The first time it starts, the Claude Switch panel opens with a short **Finish setup** screen:

| Step | What to do |
|---|---|
| ✔ kirocc (Kiro proxy) – included | Nothing — it's bundled. |
| Claude Code | If it shows ✖ *not installed*, click **Install**. A PowerShell window runs the official installer (`irm https://claude.ai/install.ps1 \| iex`). When it says *Done*, close it — the checklist updates by itself. |
| Kiro API key | Paste your `ksk_…` key and click **Save** (or press Enter). |

Your key is encrypted with Windows' built-in protection (DPAPI): only **your Windows user on this PC** can read it. It's stored in `%LOCALAPPDATA%\ClaudeSwitch\key.dat`.

When both steps show ✔, the panel switches to the main screen.

---

## 3. Daily use

**Left-click** the tray icon to open the Claude Switch panel (a Windows 11-style flyout that follows your light/dark theme):

| Control | What it does |
|---|---|
| **Kiro API** switch | Starts the Kiro proxy and points Claude Code at it. The status pill at the top turns green: *Kiro ON*. Switch off to go back to normal. |
| **Open Claude in a folder** | Pick a project folder; opens Windows Terminal (or PowerShell) there and runs `claude`. |
| **Start with Windows** switch | Starts Claude Switch automatically when you sign in. |
| **Change API key** | Replace your saved Kiro key. If Kiro is ON, the proxy restarts with the new key. |
| **View logs** | Opens the log folder. |
| **Quit** | Quits the app **and switches Claude Code back to normal**. |

Click anywhere outside the panel (or press Esc) to close it — the app keeps running in the tray.

**Right-click** the tray icon for a quick menu with the same options (Use Kiro API ✓, Open Claude in a Folder, Change API Key, Start with Windows, Logs, Quit).

The tray icon is **grey** when OFF and **coloured** when Kiro is ON.

### Typical flow

1. Left-click the tray icon → turn the **Kiro API** switch on.
2. Open any terminal (PowerShell, Windows Terminal, VS Code terminal…), go to any repo, run `claude`. It uses Kiro.
3. Done? Turn the switch off, or Quit.

> **Important:** a Claude session that is **already open** keeps the setting it started with. After switching ON or OFF, close and reopen your `claude` sessions.

### Checking it's really using Kiro

Inside Claude Code, run `/status`. With Kiro ON you should see the base URL `http://127.0.0.1:3456`.

---

## How it works

```
 claude  ──►  http://127.0.0.1:3456  (kirocc.exe, running locally)  ──►  Kiro API
              ▲
              └── set in %USERPROFILE%\.claude\settings.json "env" while ON
```

When you turn it **ON**, the app starts `kirocc.exe` (hidden, port 3456) with your key, and adds to `%USERPROFILE%\.claude\settings.json`:

```json
"env": {
  "ANTHROPIC_BASE_URL": "http://127.0.0.1:3456",
  "ANTHROPIC_AUTH_TOKEN": "dummy"
}
```

When you turn it **OFF** (or Quit, or sign out), it removes exactly those two entries and stops kirocc. Your other Claude Code settings stay as they are (same keys, same order). Before its first change the app saves a copy as `settings.json.before-claudeswitch`.

If kirocc stops while Kiro is ON, the app restarts it within a few seconds. If you restart the PC while Kiro was ON, it switches back ON the next time Claude Switch starts.

### Files the app uses

| Path | Purpose |
|---|---|
| `%LOCALAPPDATA%\ClaudeSwitch\` | The app (`ClaudeSwitch.exe`, `kirocc.exe`, icon, uninstaller) |
| `%LOCALAPPDATA%\ClaudeSwitch\key.dat` | Your Kiro key (encrypted) |
| `%LOCALAPPDATA%\ClaudeSwitch\logs\` | `app.log` and `kirocc.log` |
| `%USERPROFILE%\.claude\settings.json` | Claude Code settings (only the two `env` entries above) |
| `%USERPROFILE%\.claude\settings.json.before-claudeswitch` | One-time backup |
| `HKCU\...\CurrentVersion\Run\ClaudeSwitch` | Only if *Start with Windows* is ticked |

Tip: paste `%LOCALAPPDATA%\ClaudeSwitch` into the File Explorer address bar to open the folder.

---

## Troubleshooting

| Problem | Fix |
|---|---|
| "Windows protected your PC" | Click **More info → Run anyway**. |
| Antivirus blocks `kirocc.exe` | It's the open-source [kirocc](https://github.com/d-kuro/kirocc) proxy compiled for Windows. Allow it in your antivirus, then turn Kiro ON again. |
| Can't find the tray icon | Click the **^** next to the clock, or open **Claude Switch** from the Start Menu — it shows the window. |
| `claude` still uses my normal account | Close and reopen the Claude session. Check the icon is coloured (ON). Run `/status` in Claude. |
| "Port 3456 is used by another app" | Close the program using it. Find it with `Get-NetTCPConnection -LocalPort 3456` in PowerShell. |
| Claude errors / no reply with Kiro ON | Open **Logs** → `kirocc.log`. Often a wrong or expired key — use **Change API Key**. |
| "settings.json is not valid JSON" | Your Claude settings file has a typo. Fix it (or restore `settings.json.before-claudeswitch`) and try again. |
| `claude` not found after installing | Open a **new** terminal window (PATH updates only apply to new windows). |
| Want to go back to normal right now | Turn the Kiro API switch off, or Quit. |

Run kirocc by hand (for debugging), in PowerShell:

```powershell
$env:KIRO_API_KEY = "ksk_..."
& "$env:LOCALAPPDATA\ClaudeSwitch\kirocc.exe" -port 3456
```

---

## Uninstall

**Settings → Apps → Installed apps → Claude Switch → Uninstall.**

It switches Claude Code back to normal, stops kirocc, and removes the app, your saved key, logs and all shortcuts. Claude Code itself is not removed.

---

## For developers

```
windows/
├── README.md               this file
├── ClaudeSwitch.csproj     .NET Framework 4.8 WinForms project (single exe, no NuGet packages)
├── app.manifest            no admin prompt, DPI aware
├── src/
│   ├── Program.cs          entry point, single instance, --cleanup
│   ├── TrayApp.cs          tray icon + menu, ON/OFF logic, watchdog, quit
│   ├── PanelForm.cs        the flyout (status, Kiro switch, actions, setup / change-key screens)
│   ├── ClaudeSettings.cs   add / remove the two env entries in settings.json
│   ├── Json.cs             tiny order-preserving JSON reader/writer
│   ├── Kirocc.cs           start / stop kirocc.exe, port check
│   ├── ClaudeCode.cs       find / install / open Claude Code
│   ├── KeyStore.cs         DPAPI-encrypted key.dat
│   ├── Autostart.cs        Start with Windows (HKCU Run key)
│   ├── TrayIcons.cs        draws the ON/OFF tray icons
│   ├── AppPaths.cs         constants, paths, app.log
│   └── UI/                 owner-drawn Windows 11-style controls
│       ├── Theme.cs        light/dark palette (follows Windows), fonts, Fluent icons
│       ├── Native.cs       rounded corners + border (DWM), placeholder text
│       ├── ToggleSwitch.cs animated on/off switch
│       ├── Card.cs         rounded card + round icon/step badge
│       ├── ListRow.cs      clickable row with icon and chevron or switch
│       ├── AccentButton.cs rounded primary / subtle button
│       ├── Banner.cs       error / info message strip
│       ├── StatusPill.cs   "● Kiro ON" pill
│       ├── KeyInput.cs     rounded password box
│       └── SmoothControl.cs base class (double-buffered, hover/press)
└── installer/
    └── ClaudeSwitch.nsi    NSIS installer script
```

Build on a Mac from the repo root:

```bash
brew install go dotnet makensis   # once
./build.sh windows                # → dist/ClaudeSwitchSetup.exe
```

The build cross-compiles kirocc for Windows (x64 + ARM64), draws the icon, compiles `ClaudeSwitch.exe` and packages everything with NSIS. Bump `<Version>` in `ClaudeSwitch.csproj` for a new release — the installer uses the same version.

`ClaudeSwitch.exe --cleanup` switches Claude Code back to normal and stops kirocc without starting the UI (the uninstaller uses it).
