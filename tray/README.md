# Live Status Tray

A small Windows app that shows in the system tray whether Claude Code, Gemini or Hermes Agent is at work, also while the
plugin's panel is closed. It is separate from the plugin: installing the plugin does not install it.

| Icon | Meaning |
|---|---|
| turning arc | at least one tool is working |
| yellow, `!` | a tool needs you |
| red cross | a tool stopped with an error in the last 10 minutes |
| green disc | idle |
| gray ring | nothing recent, or nothing found |

With several at once the most urgent one shows: needs you, then error, then working. Click the icon for each tool's state,
model and last activity. For Claude Code its steps show as well, with the agents at work and their own steps beneath. Right-click it for notifications, starting with Windows (both off at first) and Quit.

## Install

Needs 64-bit Windows 10 or 11 and nothing else. In PowerShell:

```powershell
irm https://raw.githubusercontent.com/cfdfireman/Claude-Live-Status/main/tray/install.ps1 | iex
```

It downloads the ready-built app (about 55 MB, .NET is in it), checks it, puts it into `%LOCALAPPDATA%\Programs\LiveStatusTray`, adds it to the Start menu and
starts it. Run it again to update. To remove it, turn off "Start with Windows", quit it, and delete that folder and the
Start menu entry.

## Build it yourself

Needs the .NET 11 SDK.

```
dotnet publish tray/LiveStatusTray.csproj -c Release -o tray/dist
dotnet run --project tray/tests
```

`tray/release.ps1` prepares a new version for the installer; the steps are at its top.

`dotnet run --project tray/tests -- live` says once what is found on this computer.

## What it reads

Only files on this computer, only for reading, and nothing is sent anywhere. What was said is not kept. Kept are the model,
the time and whether the turn is over, and of Claude Code the names of its steps, agents and folders. Those stay in memory
and are gone when the app ends.

- **Claude Code:** `~/.claude/projects` (or `CLAUDE_CONFIG_DIR`)
- **Gemini CLI and Antigravity:** `~/.gemini` (or `GEMINI_CLI_HOME`)
- **Hermes Agent:** `state.db` in `%LOCALAPPDATA%\hermes` or `~/.hermes` (or `HERMES_HOME`)

## Good to know

- Steps show for Claude Code only, not for Gemini and Hermes.
- "Needs you" covers questions and plans of Claude Code. A plain permission prompt still shows as working.
- Chats in a browser and the Gemini desktop app are not seen.
- A tool that ends in the middle of a turn shows as working for up to 10 minutes.
- A Hermes folder set with `/live-status hermes folder` is not known here; use `HERMES_HOME`.
- `src/Gemini.cs` and `src/Hermes.cs` are ported from `hooks/others`. A change in one place belongs in the other too.
